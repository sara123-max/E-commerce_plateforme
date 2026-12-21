using CleanArchitecture.Application.Common.Interfaces;
using CleanArchitecture.Application.Features.Subscriptions;
using CleanArchitecture.Domain.Entities;
using CleanArchitecture.Domain.Enums;

namespace CleanArchitecture.Application.Features.Members;

/// <param name="Used">Owner + active members + pending invitations not yet expired (D37, D53).</param>
/// <param name="Max">The running trial / plan's user limit; null = unlimited, or no running subscription.</param>
/// <param name="Available">Seats left (never negative: after a downgrade the shop may be above its limit).</param>
public sealed record TeamSeatsDto(int Used, int? Max, int? Available);

/// <param name="CanManage">The signed-in user may disable, enable or remove this member (D52). Computed by the server.</param>
public sealed record TeamMemberDto(
    string UserId, string FullName, string? Email, string? Phone, StoreRole Role, MemberStatus Status,
    DateTimeOffset? InvitedAt, DateTimeOffset? JoinedAt, bool IsCurrentUser, bool CanManage);

/// <param name="Status">Pending, or Expired when the 7 days are over (decided by the date).</param>
/// <param name="CanManage">The signed-in user may resend or revoke this invitation (D52).</param>
public sealed record TeamInvitationDto(
    int Id, VerificationChannel Channel, string Contact, StoreRole Role, InvitationStatus Status,
    DateTimeOffset InvitedAt, DateTimeOffset ExpiresAt, DateTimeOffset LastSentAt, int SendCount,
    DateTimeOffset ResendAvailableAt, bool CanManage)
{
    internal static TeamInvitationDto From(StaffInvitation invitation, DateTimeOffset now, bool canManage) => new(
        invitation.Id, invitation.Channel, invitation.Contact, invitation.Role,
        invitation.Status == InvitationStatus.Pending && !invitation.IsOpenAt(now) ? InvitationStatus.Expired : invitation.Status,
        invitation.InvitedAt, invitation.ExpiresAt, invitation.LastSentAt, invitation.SendCount,
        invitation.ResendAvailableAt, canManage);
}

public sealed record TeamDto(TeamSeatsDto Seats, IReadOnlyList<TeamMemberDto> Members, IReadOnlyList<TeamInvitationDto> Invitations);

/// <summary>
/// The team page of the CURRENT shop (US-010…012): seats, members and invitations waiting for an answer.
/// The tenant query filter guarantees that nothing of another shop can appear.
/// </summary>
public sealed record GetTeamQuery : IRequest<TeamDto>;

public sealed class GetTeamQueryHandler : IRequestHandler<GetTeamQuery, TeamDto>
{
    private readonly IApplicationDbContext _context;
    private readonly IUserAccounts _accounts;
    private readonly IUser _user;
    private readonly ICurrentMembership _membership;
    private readonly TimeProvider _time;

    public GetTeamQueryHandler(
        IApplicationDbContext context, IUserAccounts accounts, IUser user, ICurrentMembership membership, TimeProvider time)
    {
        _context = context;
        _accounts = accounts;
        _user = user;
        _membership = membership;
        _time = time;
    }

    public async Task<TeamDto> Handle(GetTeamQuery request, CancellationToken cancellationToken)
    {
        var actor = TeamActor.Current(_user, _membership);
        var now = _time.GetUtcNow();

        // Ordered in memory: the role is stored as text, and the Owner must come first (enum order).
        var members = (await _context.StoreMembers.AsNoTracking().ToListAsync(cancellationToken))
            .OrderBy(m => m.Role)
            .ThenBy(m => m.JoinedAt ?? m.InvitedAt)
            .ToList();

        var people = await _accounts.GetSummariesAsync([.. members.Select(m => m.UserId)], cancellationToken);

        // Waiting for an answer: pending rows (open or past their 7 days). Accepted / revoked ones are history (audit log).
        var invitations = await _context.StaffInvitations.AsNoTracking()
            .Where(i => i.Status == InvitationStatus.Pending)
            .OrderByDescending(i => i.InvitedAt)
            .ToListAsync(cancellationToken);

        var running = await SubscriptionRules.RunningAsync(_context, now, cancellationToken);
        var used = await SubscriptionRules.SeatsUsedAsync(_context, now, cancellationToken);
        var max = running?.UserLimit;

        return new TeamDto(
            new TeamSeatsDto(used, max, max is { } limit ? Math.Max(0, limit - used) : null),
            [
                .. members.Select(m =>
                {
                    var person = people.GetValueOrDefault(m.UserId);
                    return new TeamMemberDto(
                        m.UserId, person?.FullName ?? string.Empty, person?.Email, person?.Phone, m.Role, m.Status,
                        m.InvitedAt, m.JoinedAt, m.UserId == actor.UserId, TeamRules.CanManageMember(actor, m.UserId, m.Role));
                }),
            ],
            [.. invitations.Select(i => TeamInvitationDto.From(i, now, TeamRules.CanManageRole(actor.Role, i.Role)))]);
    }
}

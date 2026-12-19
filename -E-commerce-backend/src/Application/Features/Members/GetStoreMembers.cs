using CleanArchitecture.Application.Common.Interfaces;
using CleanArchitecture.Domain.Enums;

namespace CleanArchitecture.Application.Features.Members;

public sealed record StoreMemberDto(
    string UserId, string FullName, string? Email, string? Phone, StoreRole Role, MemberStatus Status,
    DateTimeOffset? InvitedAt, DateTimeOffset? JoinedAt);

/// <summary>
/// The staff of the CURRENT shop (US-010 list). The shop comes from the server-side tenant context:
/// the tenant query filter guarantees that no other shop's members can appear.
/// </summary>
public sealed record GetStoreMembersQuery : IRequest<IReadOnlyList<StoreMemberDto>>;

public sealed class GetStoreMembersQueryHandler : IRequestHandler<GetStoreMembersQuery, IReadOnlyList<StoreMemberDto>>
{
    private readonly IApplicationDbContext _context;
    private readonly IUserAccounts _accounts;

    public GetStoreMembersQueryHandler(IApplicationDbContext context, IUserAccounts accounts)
    {
        _context = context;
        _accounts = accounts;
    }

    public async Task<IReadOnlyList<StoreMemberDto>> Handle(GetStoreMembersQuery request, CancellationToken cancellationToken)
    {
        var members = await _context.StoreMembers
            .OrderBy(m => m.JoinedAt ?? m.InvitedAt)
            .Select(m => new { m.UserId, m.Role, m.Status, m.InvitedAt, m.JoinedAt })
            .ToListAsync(cancellationToken);

        var people = await _accounts.GetSummariesAsync([.. members.Select(m => m.UserId)], cancellationToken);

        return
        [
            .. members.Select(m =>
            {
                var person = people.GetValueOrDefault(m.UserId);
                return new StoreMemberDto(
                    m.UserId, person?.FullName ?? string.Empty, person?.Email, person?.Phone,
                    m.Role, m.Status, m.InvitedAt, m.JoinedAt);
            }),
        ];
    }
}

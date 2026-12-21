using System.Globalization;
using CleanArchitecture.Application.Common.Auditing;
using CleanArchitecture.Application.Common.Exceptions;
using CleanArchitecture.Application.Common.Interfaces;
using CleanArchitecture.Application.Common.Security;
using CleanArchitecture.Application.Features.Auth.Common;
using CleanArchitecture.Application.Features.Subscriptions;
using CleanArchitecture.Domain.Constants;
using CleanArchitecture.Domain.Entities;
using CleanArchitecture.Domain.Enums;

namespace CleanArchitecture.Application.Features.Members;

/// <summary>Shared steps of the invitation commands (current shop only, tenant-filtered).</summary>
internal static class InvitationSteps
{
    public static async Task<string> StoreNameAsync(IApplicationDbContext context, ITenantContext tenant, CancellationToken ct)
    {
        var storeId = tenant.RequiredStoreId;
        return await context.Stores.Where(s => s.Id == storeId).Select(s => s.Name).SingleAsync(ct);
    }

    public static async Task<StaffInvitation> FindAsync(IApplicationDbContext context, int id, CancellationToken ct) =>
        await context.StaffInvitations.FirstOrDefaultAsync(i => i.Id == id, ct)
        ?? throw new ResourceNotFoundException("Invitation introuvable.");

    /// <summary>Audit details of an invitation: masked contact, role, channel. Never the token.</summary>
    public static string Details(StaffInvitation invitation) => AuditTrail.Details(new
    {
        contact = ContactMasking.Mask(invitation.Channel, invitation.Contact),
        role = invitation.Role.ToString(),
        channel = invitation.Channel.ToString(),
    });

    public static AuditEntry Entry(string action, TeamActor actor, int storeId, StaffInvitation invitation) =>
        new(action, actor.UserId, UserName: null, IpAddress: null, storeId,
            EntityType: nameof(StaffInvitation), EntityId: invitation.Id.ToString(CultureInfo.InvariantCulture),
            NewValues: Details(invitation));
}

// ---------------------------------------------------------------- Invite (US-010)

/// <summary>
/// Invites a person to the CURRENT shop's team by email or phone, with a role chosen by the inviter (D52).
/// Checks, in one transaction under the shop's "limits" lock: the person is not already in the team, no other
/// invitation is pending for the same contact, a seat is free (D53). The link is then sent; if sending fails,
/// everything is rolled back and nothing is shown as sent.
/// </summary>
public sealed record InviteStaffCommand(string Contact, StoreRole Role) : IRequest<TeamInvitationDto>;

public sealed class InviteStaffCommandValidator : AbstractValidator<InviteStaffCommand>
{
    public InviteStaffCommandValidator()
    {
        RuleFor(x => x.Contact)
            .NotEmpty().WithMessage("Indiquez l'adresse e-mail ou le numéro de téléphone de la personne à inviter.")
            .MaximumLength(256).WithMessage("Contact trop long.")
            .Must(contact => StaffContact.Parse(contact) is not null).WithMessage(StaffContact.InvalidMessage)
            .OverridePropertyName("contact");

        RuleFor(x => x.Role)
            .Must(role => Enum.IsDefined(role) && role != StoreRole.Owner)
            .WithMessage("Choisissez un rôle : administrateur, gestionnaire produits, gestionnaire commandes ou service client.")
            .OverridePropertyName("role");
    }
}

public sealed class InviteStaffCommandHandler : IRequestHandler<InviteStaffCommand, TeamInvitationDto>
{
    private readonly IApplicationDbContext _context;
    private readonly ITenantContext _tenant;
    private readonly IUser _user;
    private readonly ICurrentMembership _membership;
    private readonly IUserAccounts _accounts;
    private readonly PlanLimits _limits;
    private readonly StaffInvitationSender _sender;
    private readonly AuditTrail _audit;
    private readonly TimeProvider _time;

    public InviteStaffCommandHandler(
        IApplicationDbContext context, ITenantContext tenant, IUser user, ICurrentMembership membership, IUserAccounts accounts,
        PlanLimits limits, StaffInvitationSender sender, AuditTrail audit, TimeProvider time)
    {
        _context = context;
        _tenant = tenant;
        _user = user;
        _membership = membership;
        _accounts = accounts;
        _limits = limits;
        _sender = sender;
        _audit = audit;
        _time = time;
    }

    public async Task<TeamInvitationDto> Handle(InviteStaffCommand request, CancellationToken cancellationToken)
    {
        var actor = TeamActor.Current(_user, _membership);
        TeamRules.EnsureCanManageRole(actor, request.Role);

        var (channel, contact) = StaffContact.Parse(request.Contact)
                                 ?? throw AuthErrors.Field("contact", StaffContact.InvalidMessage);
        var storeId = _tenant.RequiredStoreId;
        var storeName = await InvitationSteps.StoreNameAsync(_context, _tenant, cancellationToken);

        // Already in the team? (Only this shop's memberships are visible: tenant filter.)
        var (email, phone) = StaffContact.AsLookup(channel, contact);
        var account = await _accounts.FindStaffByContactAsync(email, phone, cancellationToken);
        if (account is not null)
        {
            if (account.Kind != UserKind.Staff)
            {
                throw AuthErrors.Field("contact", "Ce contact ne peut pas être invité.");
            }

            var status = await _context.StoreMembers
                .Where(m => m.UserId == account.Id)
                .Select(m => (MemberStatus?)m.Status)
                .FirstOrDefaultAsync(cancellationToken);

            if (status is not null)
            {
                throw new ConflictException(status == MemberStatus.Disabled
                    ? "Cette personne fait déjà partie de l'équipe (accès désactivé) : réactivez-la plutôt que de l'inviter."
                    : "Cette personne fait déjà partie de l'équipe.");
            }
        }

        // 256-bit random token: sent once in the link, only its hash is stored, never logged.
        var token = SecureTokens.NewToken();

        try
        {
            var invitation = await _context.ExecuteInTransactionAsync(async () =>
            {
                await _context.AcquireShopLockAsync(ShopLock.Limits, cancellationToken);
                var now = _time.GetUtcNow();

                var previous = await _context.StaffInvitations
                    .FirstOrDefaultAsync(i => i.Contact == contact && i.Status == InvitationStatus.Pending, cancellationToken);

                if (previous is not null)
                {
                    if (previous.IsOpenAt(now))
                    {
                        throw new ConflictException(
                            "Une invitation est déjà en attente pour ce contact. Renvoyez-la ou annulez-la.");
                    }

                    // Past its 7 days: closed, so the new one can take its place (filtered unique index).
                    previous.MarkExpired(now);
                    await _context.SaveChangesAsync(cancellationToken);
                }

                await _limits.EnsureCanAddMemberAsync(cancellationToken);

                var created = StaffInvitation.Create(channel, contact, request.Role, SecureTokens.Hash(token), actor.UserId, now);
                _context.StaffInvitations.Add(created);
                await _context.SaveChangesAsync(cancellationToken); // assigns the id

                _audit.Add(InvitationSteps.Entry(AuditActions.InvitationSent, actor, storeId, created));
                await _context.SaveChangesAsync(cancellationToken);

                // Sent last, inside the transaction: a failed send rolls everything back (no fake "sent").
                await _sender.SendAsync(created, token, storeName, cancellationToken);
                return created;
            }, cancellationToken);

            return TeamInvitationDto.From(invitation, _time.GetUtcNow(), canManage: true);
        }
        catch (DbUpdateException)
        {
            // Two simultaneous invitations of the same contact: the unique index keeps only one.
            throw new ConflictException("Une invitation est déjà en attente pour ce contact. Renvoyez-la ou annulez-la.");
        }
    }
}

// ---------------------------------------------------------------- Resend

/// <summary>
/// Sends a pending invitation again with a NEW link (the previous one stops working) valid 7 more days. 1-minute
/// cooldown, 5 sends at most. An invitation past its 7 days holds no seat, so a seat is checked again before renewing it.
/// </summary>
public sealed record ResendInvitationCommand(int Id) : IRequest<TeamInvitationDto>;

public sealed class ResendInvitationCommandHandler : IRequestHandler<ResendInvitationCommand, TeamInvitationDto>
{
    private readonly IApplicationDbContext _context;
    private readonly ITenantContext _tenant;
    private readonly IUser _user;
    private readonly ICurrentMembership _membership;
    private readonly PlanLimits _limits;
    private readonly StaffInvitationSender _sender;
    private readonly AuditTrail _audit;
    private readonly TimeProvider _time;

    public ResendInvitationCommandHandler(
        IApplicationDbContext context, ITenantContext tenant, IUser user, ICurrentMembership membership,
        PlanLimits limits, StaffInvitationSender sender, AuditTrail audit, TimeProvider time)
    {
        _context = context;
        _tenant = tenant;
        _user = user;
        _membership = membership;
        _limits = limits;
        _sender = sender;
        _audit = audit;
        _time = time;
    }

    public async Task<TeamInvitationDto> Handle(ResendInvitationCommand request, CancellationToken cancellationToken)
    {
        var actor = TeamActor.Current(_user, _membership);
        var storeId = _tenant.RequiredStoreId;
        var storeName = await InvitationSteps.StoreNameAsync(_context, _tenant, cancellationToken);
        var token = SecureTokens.NewToken();

        var invitation = await _context.ExecuteInTransactionAsync(async () =>
        {
            await _context.AcquireShopLockAsync(ShopLock.Limits, cancellationToken);
            var now = _time.GetUtcNow();

            var row = await InvitationSteps.FindAsync(_context, request.Id, cancellationToken);
            TeamRules.EnsureCanManageRole(actor, row.Role);

            if (row.Status == InvitationStatus.Pending && !row.IsOpenAt(now))
            {
                await _limits.EnsureCanAddMemberAsync(cancellationToken);
            }

            row.Resend(SecureTokens.Hash(token), now);
            _audit.Add(InvitationSteps.Entry(AuditActions.InvitationResent, actor, storeId, row));
            await _context.SaveChangesAsync(cancellationToken);

            await _sender.SendAsync(row, token, storeName, cancellationToken);
            return row;
        }, cancellationToken);

        return TeamInvitationDto.From(invitation, _time.GetUtcNow(), canManage: true);
    }
}

// ---------------------------------------------------------------- Revoke

/// <summary>Cancels a pending invitation: its link stops working at once and its seat is freed.</summary>
public sealed record RevokeInvitationCommand(int Id) : IRequest;

public sealed class RevokeInvitationCommandHandler : IRequestHandler<RevokeInvitationCommand>
{
    private readonly IApplicationDbContext _context;
    private readonly ITenantContext _tenant;
    private readonly IUser _user;
    private readonly ICurrentMembership _membership;
    private readonly AuditTrail _audit;
    private readonly TimeProvider _time;

    public RevokeInvitationCommandHandler(
        IApplicationDbContext context, ITenantContext tenant, IUser user, ICurrentMembership membership, AuditTrail audit, TimeProvider time)
    {
        _context = context;
        _tenant = tenant;
        _user = user;
        _membership = membership;
        _audit = audit;
        _time = time;
    }

    public async Task Handle(RevokeInvitationCommand request, CancellationToken cancellationToken)
    {
        var actor = TeamActor.Current(_user, _membership);
        var storeId = _tenant.RequiredStoreId;

        // Same lock as the acceptance: an invitation cannot be revoked and accepted at the same moment.
        await _context.ExecuteInTransactionAsync(async () =>
        {
            await _context.AcquireShopLockAsync(ShopLock.Limits, cancellationToken);

            var invitation = await InvitationSteps.FindAsync(_context, request.Id, cancellationToken);
            TeamRules.EnsureCanManageRole(actor, invitation.Role);

            if (invitation.Status != InvitationStatus.Pending)
            {
                throw new ConflictException("Cette invitation n'est plus en attente (déjà acceptée ou annulée).");
            }

            invitation.Revoke(actor.UserId, _time.GetUtcNow());
            _audit.Add(InvitationSteps.Entry(AuditActions.InvitationRevoked, actor, storeId, invitation));
            await _context.SaveChangesAsync(cancellationToken);
            return true;
        }, cancellationToken);
    }
}

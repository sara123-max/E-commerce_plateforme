using CleanArchitecture.Application.Common.Auditing;
using CleanArchitecture.Application.Common.Exceptions;
using CleanArchitecture.Application.Common.Interfaces;
using CleanArchitecture.Application.Features.Subscriptions;
using CleanArchitecture.Domain.Constants;
using CleanArchitecture.Domain.Entities;
using CleanArchitecture.Domain.Enums;
using CleanArchitecture.Domain.Exceptions;

namespace CleanArchitecture.Application.Features.Members;

public enum MemberAction
{
    Disable = 1,
    Enable = 2,
    Remove = 3
}

/// <summary>
/// Disables, re-enables or removes a member of the CURRENT shop (US-011, D52). The Owner is protected, nobody acts on
/// themselves, an Administrator only manages the roles below Administrator. The effect is immediate: the tenant
/// resolution checks the membership on every request. Removing deletes the MEMBERSHIP only, never the account (which
/// may belong to other shops). Disabling and removing free a seat; re-enabling takes one (checked under the lock, D53).
/// </summary>
public sealed record ManageMemberCommand(string UserId, MemberAction Action) : IRequest;

public sealed class ManageMemberCommandHandler : IRequestHandler<ManageMemberCommand>
{
    private readonly IApplicationDbContext _context;
    private readonly ITenantContext _tenant;
    private readonly IUser _user;
    private readonly ICurrentMembership _membership;
    private readonly PlanLimits _limits;
    private readonly AuditTrail _audit;

    public ManageMemberCommandHandler(
        IApplicationDbContext context, ITenantContext tenant, IUser user, ICurrentMembership membership, PlanLimits limits, AuditTrail audit)
    {
        _context = context;
        _tenant = tenant;
        _user = user;
        _membership = membership;
        _limits = limits;
        _audit = audit;
    }

    public async Task Handle(ManageMemberCommand request, CancellationToken cancellationToken)
    {
        var actor = TeamActor.Current(_user, _membership);
        var storeId = _tenant.RequiredStoreId;

        await _context.ExecuteInTransactionAsync(async () =>
        {
            await _context.AcquireShopLockAsync(ShopLock.Limits, cancellationToken);

            var member = await _context.StoreMembers.FirstOrDefaultAsync(m => m.UserId == request.UserId, cancellationToken)
                         ?? throw new ResourceNotFoundException("Membre introuvable.");

            if (member.UserId == actor.UserId)
            {
                throw new AccessDeniedException("Vous ne pouvez pas modifier votre propre accès.");
            }

            TeamRules.EnsureCanManageRole(actor, member.Role);

            string action;
            switch (request.Action)
            {
                case MemberAction.Disable:
                    if (member.Status == MemberStatus.Disabled)
                    {
                        throw new ConflictException("Ce membre est déjà désactivé.");
                    }

                    member.Disable();
                    action = AuditActions.MemberDisabled;
                    break;

                case MemberAction.Enable:
                    if (member.Status != MemberStatus.Disabled)
                    {
                        throw new ConflictException("Ce membre est déjà actif.");
                    }

                    await _limits.EnsureCanAddMemberAsync(cancellationToken);
                    member.Enable();
                    action = AuditActions.MemberEnabled;
                    break;

                case MemberAction.Remove:
                    _context.StoreMembers.Remove(member);
                    action = AuditActions.MemberRemoved;
                    break;

                default:
                    throw new DomainException("Action inconnue.");
            }

            _audit.Add(new AuditEntry(action, actor.UserId, UserName: null, IpAddress: null, storeId,
                EntityType: nameof(StoreMember), EntityId: member.UserId,
                NewValues: AuditTrail.Details(new { role = member.Role.ToString() })));
            await _context.SaveChangesAsync(cancellationToken);
            return true;
        }, cancellationToken);
    }
}

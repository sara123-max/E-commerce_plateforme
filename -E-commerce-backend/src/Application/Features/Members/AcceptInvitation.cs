using CleanArchitecture.Application.Common.Auditing;
using CleanArchitecture.Application.Common.Exceptions;
using CleanArchitecture.Application.Common.Interfaces;
using CleanArchitecture.Application.Common.Security;
using CleanArchitecture.Application.Common.Tenancy;
using CleanArchitecture.Application.Features.Auth.Common;
using CleanArchitecture.Application.Features.Subscriptions;
using CleanArchitecture.Domain.Constants;
using CleanArchitecture.Domain.Entities;
using CleanArchitecture.Domain.Enums;

namespace CleanArchitecture.Application.Features.Members;

/// <summary>
/// Finds an OPEN invitation from the token of its link (public endpoints, before any shop is known). The token is
/// hashed and compared to the stored hash: the token itself is never stored nor logged.
/// </summary>
internal static class InvitationLinks
{
    public const string InvalidMessage = "Ce lien d'invitation n'est plus valide. Demandez une nouvelle invitation à la boutique.";

    private static readonly string[] TenantFilter = [TenantQueryFilter.Name];

    public sealed record Found(int Id, int StoreId, string StoreName, StoreStatus StoreStatus, VerificationChannel Channel,
        string Contact, StoreRole Role, InvitationStatus Status, DateTimeOffset ExpiresAt);

    public static Task<Found?> FindAsync(IApplicationDbContext context, string token, CancellationToken ct)
    {
        var hash = SecureTokens.Hash(token.Trim());

        // No shop is known yet: the invitation is found by the hash of a 256-bit secret, which identifies one row of
        // one shop. The tenant filter is bypassed for this single lookup only.
        return context.StaffInvitations
            .IgnoreQueryFilters(TenantFilter)
            .Where(i => i.TokenHash == hash)
            .Select(i => new Found(i.Id, i.StoreId, i.Store.Name, i.Store.Status, i.Channel, i.Contact, i.Role, i.Status, i.ExpiresAt))
            .FirstOrDefaultAsync(ct);
    }

    public static bool IsOpen(Found invitation, DateTimeOffset now) =>
        invitation.Status == InvitationStatus.Pending && invitation.ExpiresAt > now;
}

// ---------------------------------------------------------------- Lookup (invitation page)

/// <param name="Contact">Masked ("a***@mail.tn"): the page confirms who the link is for without revealing it fully.</param>
/// <param name="HasAccount">A TUNIshop account already uses this contact: the page asks for its password only.</param>
public sealed record InvitationPreviewDto(
    string StoreName, StoreRole Role, VerificationChannel Channel, string Contact, DateTimeOffset ExpiresAt, bool HasAccount);

public sealed record LookupInvitationQuery(string Token) : IRequest<InvitationPreviewDto>;

public sealed class LookupInvitationQueryValidator : AbstractValidator<LookupInvitationQuery>
{
    public LookupInvitationQueryValidator()
    {
        RuleFor(x => x.Token)
            .NotEmpty().WithMessage(InvitationLinks.InvalidMessage)
            .MaximumLength(128).WithMessage(InvitationLinks.InvalidMessage)
            .OverridePropertyName("token");
    }
}

public sealed class LookupInvitationQueryHandler : IRequestHandler<LookupInvitationQuery, InvitationPreviewDto>
{
    private readonly IApplicationDbContext _context;
    private readonly IUserAccounts _accounts;
    private readonly TimeProvider _time;

    public LookupInvitationQueryHandler(IApplicationDbContext context, IUserAccounts accounts, TimeProvider time)
    {
        _context = context;
        _accounts = accounts;
        _time = time;
    }

    public async Task<InvitationPreviewDto> Handle(LookupInvitationQuery request, CancellationToken cancellationToken)
    {
        var invitation = await InvitationLinks.FindAsync(_context, request.Token, cancellationToken);
        if (invitation is null || !InvitationLinks.IsOpen(invitation, _time.GetUtcNow()))
        {
            throw AuthErrors.Field("token", InvitationLinks.InvalidMessage);
        }

        var (email, phone) = StaffContact.AsLookup(invitation.Channel, invitation.Contact);
        var account = await _accounts.FindStaffByContactAsync(email, phone, cancellationToken);

        return new InvitationPreviewDto(
            invitation.StoreName, invitation.Role, invitation.Channel,
            ContactMasking.Mask(invitation.Channel, invitation.Contact), invitation.ExpiresAt,
            HasAccount: account is not null);
    }
}

// ---------------------------------------------------------------- Accept (US-012)

/// <summary>
/// Accepts an invitation from its link (D52). The person never chooses the shop nor the role: both come from the
/// invitation. If a staff account already uses the invited contact, its password must be given (lockout applies,
/// no second account is created); otherwise a new account is created with this contact (proven by the link).
/// In one transaction under the shop's "limits" lock: the invitation is re-checked (still open), the seat limit is
/// re-checked (D53), the membership is created and the invitation is closed (single use). A session for THAT shop
/// is then opened.
/// </summary>
public sealed record AcceptInvitationCommand(string Token, string? FullName, string Password, string? IpAddress)
    : IRequest<IssuedSession>;

public sealed class AcceptInvitationCommandValidator : AbstractValidator<AcceptInvitationCommand>
{
    public AcceptInvitationCommandValidator()
    {
        RuleFor(x => x.Token)
            .NotEmpty().WithMessage(InvitationLinks.InvalidMessage)
            .MaximumLength(128).WithMessage(InvitationLinks.InvalidMessage)
            .OverridePropertyName("token");

        RuleFor(x => x.FullName)
            .MaximumLength(150).WithMessage("Le nom complet est trop long (150 caractères maximum).")
            .OverridePropertyName("fullName");

        RuleFor(x => x.Password)
            .NotEmpty().WithMessage("Le mot de passe est obligatoire.")
            .MaximumLength(128).WithMessage("Le mot de passe est trop long.")
            .OverridePropertyName("password");
    }
}

public sealed class AcceptInvitationCommandHandler : IRequestHandler<AcceptInvitationCommand, IssuedSession>
{
    public const string WrongPasswordMessage =
        "Mot de passe incorrect. Après 5 échecs, le compte est bloqué 15 minutes.";

    private readonly IApplicationDbContext _context;
    private readonly ITenantContext _tenant;
    private readonly IUserAccounts _accounts;
    private readonly IPasswordService _passwords;
    private readonly PlanLimits _limits;
    private readonly SessionIssuer _sessions;
    private readonly AuditTrail _audit;
    private readonly TimeProvider _time;

    public AcceptInvitationCommandHandler(
        IApplicationDbContext context, ITenantContext tenant, IUserAccounts accounts, IPasswordService passwords,
        PlanLimits limits, SessionIssuer sessions, AuditTrail audit, TimeProvider time)
    {
        _context = context;
        _tenant = tenant;
        _accounts = accounts;
        _passwords = passwords;
        _limits = limits;
        _sessions = sessions;
        _audit = audit;
        _time = time;
    }

    private Task AuditFailureAsync(AcceptInvitationCommand request, int? storeId, string? userId, string? masked, string reason, CancellationToken ct) =>
        _audit.WriteNowAsync(
            new AuditEntry(AuditActions.InvitationAcceptFailed, userId, masked, request.IpAddress, storeId,
                NewValues: AuditTrail.Details(new { reason })),
            ct);

    public async Task<IssuedSession> Handle(AcceptInvitationCommand request, CancellationToken cancellationToken)
    {
        var found = await InvitationLinks.FindAsync(_context, request.Token, cancellationToken);
        if (found is null || !InvitationLinks.IsOpen(found, _time.GetUtcNow()))
        {
            await AuditFailureAsync(request, found?.StoreId, null, null, found is null ? "unknown-link" : "link-closed", cancellationToken);
            throw AuthErrors.Field("token", InvitationLinks.InvalidMessage);
        }

        // A request sent with the access token of ANOTHER shop already has that shop as its tenant, and a request can
        // never switch shops: the page must call this endpoint without the session (the frontend does).
        if (_tenant.StoreId is { } current && current != found.StoreId)
        {
            throw new ConflictException("Vous êtes connecté à une autre boutique. Déconnectez-vous, puis rouvrez le lien d'invitation.");
        }

        // Server-verified shop: the one of the invitation matching the secret token (never an id sent by the client).
        _tenant.SetStore(found.StoreId);
        var masked = ContactMasking.Mask(found.Channel, found.Contact);

        if (found.StoreStatus != StoreStatus.Active)
        {
            await AuditFailureAsync(request, found.StoreId, null, masked, "store-suspended", cancellationToken);
            throw new AccessDeniedException("Cette boutique est momentanément indisponible.");
        }

        var (email, phone) = StaffContact.AsLookup(found.Channel, found.Contact);
        var account = await _accounts.FindStaffByContactAsync(email, phone, cancellationToken);
        string? newPasswordHash = null;

        if (account is not null)
        {
            if (account.Kind != UserKind.Staff)
            {
                await AuditFailureAsync(request, found.StoreId, account.Id, masked, "not-a-staff-account", cancellationToken);
                throw AuthErrors.Field("token", "Ce compte ne peut pas rejoindre une boutique.");
            }

            // The existing account proves it is its owner with its password (Identity lockout: 5 failures = 15 minutes).
            var check = await _accounts.CheckCredentialsAsync(email, phone, request.Password, cancellationToken);
            switch (check.Status)
            {
                case CredentialStatus.Invalid:
                case CredentialStatus.LockedOut:
                    await AuditFailureAsync(request, found.StoreId, account.Id, masked,
                        check.Status == CredentialStatus.LockedOut && !check.LockoutStarted ? "locked-out" : "wrong-password",
                        cancellationToken);
                    if (check.LockoutStarted)
                    {
                        await _audit.WriteNowAsync(
                            new AuditEntry(AuditActions.AccountLocked, account.Id, masked, request.IpAddress), cancellationToken);
                    }

                    throw new AuthenticationFailedException(WrongPasswordMessage);
                case CredentialStatus.Disabled:
                    await AuditFailureAsync(request, found.StoreId, account.Id, masked, "account-disabled", cancellationToken);
                    throw new AccessDeniedException("Ce compte est désactivé.");
            }
        }
        else
        {
            if (string.IsNullOrWhiteSpace(request.FullName))
            {
                throw AuthErrors.Field("fullName", "Le nom complet est obligatoire.");
            }

            var passwordErrors = await _passwords.ValidateAsync(request.Password);
            if (passwordErrors.Count > 0)
            {
                throw AuthErrors.Field("password", [.. passwordErrors]);
            }

            newPasswordHash = _passwords.Hash(request.Password);
        }

        var tokenHash = SecureTokens.Hash(request.Token.Trim());
        string userId;
        try
        {
            userId = await _context.ExecuteInTransactionAsync(async () =>
            {
                await _context.AcquireShopLockAsync(ShopLock.Limits, cancellationToken);
                var now = _time.GetUtcNow();

                // Re-read under the lock: revoked, resent (new token) or accepted meanwhile = no longer valid.
                var invitation = await _context.StaffInvitations.FirstOrDefaultAsync(
                    i => i.Id == found.Id && i.TokenHash == tokenHash, cancellationToken);
                if (invitation is null || !invitation.IsOpenAt(now))
                {
                    throw AuthErrors.Field("token", InvitationLinks.InvalidMessage);
                }

                await _limits.EnsureCanAcceptInvitationAsync(cancellationToken);

                var memberId = account?.Id ?? await _accounts.CreateStaffAccountAsync(
                    new NewStaffAccount(
                        request.FullName!.Trim(), email, phone, newPasswordHash!,
                        // The link was received at this contact: it is verified.
                        EmailConfirmed: found.Channel == VerificationChannel.Email,
                        PhoneConfirmed: found.Channel == VerificationChannel.Sms),
                    cancellationToken);

                if (await _context.StoreMembers.AnyAsync(m => m.UserId == memberId, cancellationToken))
                {
                    throw new ConflictException("Vous faites déjà partie de l'équipe de cette boutique.");
                }

                _context.StoreMembers.Add(StoreMember.JoinFromInvitation(memberId, invitation.Role, invitation.InvitedAt, now));
                invitation.Accept(memberId, now);

                if (account is null)
                {
                    _audit.Add(new AuditEntry(AuditActions.AccountCreated, memberId, masked, request.IpAddress, found.StoreId,
                        EntityType: "User", EntityId: memberId));
                }

                _audit.Add(new AuditEntry(AuditActions.InvitationAccepted, memberId, masked, request.IpAddress, found.StoreId,
                    EntityType: nameof(StaffInvitation), EntityId: invitation.Id.ToString(System.Globalization.CultureInfo.InvariantCulture),
                    NewValues: InvitationSteps.Details(invitation)));
                _audit.Add(new AuditEntry(AuditActions.MemberAdded, memberId, masked, request.IpAddress, found.StoreId,
                    EntityType: nameof(StoreMember), EntityId: memberId,
                    NewValues: AuditTrail.Details(new { role = invitation.Role.ToString() })));

                await _context.SaveChangesAsync(cancellationToken);
                return memberId;
            }, cancellationToken);
        }
        catch (DbUpdateException)
        {
            // The same contact accepted two invitations at the same moment, or the membership was just created.
            throw new ConflictException("Cette invitation vient d'être utilisée. Rechargez la page ou connectez-vous.");
        }

        return await _sessions.IssueAsync(userId, found.StoreId, request.IpAddress, cancellationToken);
    }
}

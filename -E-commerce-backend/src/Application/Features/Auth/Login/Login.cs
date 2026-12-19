using CleanArchitecture.Application.Common.Auditing;
using CleanArchitecture.Application.Common.Exceptions;
using CleanArchitecture.Application.Common.Interfaces;
using CleanArchitecture.Application.Common.Tenancy;
using CleanArchitecture.Application.Features.Auth.Common;
using CleanArchitecture.Domain.Common;
using CleanArchitecture.Domain.Constants;
using CleanArchitecture.Domain.Enums;

namespace CleanArchitecture.Application.Features.Auth.Login;

/// <summary>Merchant / staff / Super Admin login with email OR phone + password.</summary>
public sealed record LoginCommand(string Identifier, string Password, string? IpAddress) : IRequest<IssuedSession>;

public sealed class LoginCommandValidator : AbstractValidator<LoginCommand>
{
    public LoginCommandValidator()
    {
        RuleFor(x => x.Identifier)
            .NotEmpty().WithMessage("Indiquez votre adresse e-mail ou votre numéro de téléphone.")
            .MaximumLength(256)
            .OverridePropertyName("identifier");

        RuleFor(x => x.Password)
            .NotEmpty().WithMessage("Le mot de passe est obligatoire.")
            .MaximumLength(128)
            .OverridePropertyName("password");
    }
}

public sealed class LoginCommandHandler : IRequestHandler<LoginCommand, IssuedSession>
{
    /// <summary>Same answer for unknown account, wrong password and locked account: no account enumeration.</summary>
    public const string InvalidCredentialsMessage =
        "Identifiant ou mot de passe incorrect. Après 5 échecs, le compte est bloqué 15 minutes.";

    private static readonly string[] TenantFilter = [TenantQueryFilter.Name];

    private readonly IApplicationDbContext _context;
    private readonly IUserAccounts _accounts;
    private readonly SessionIssuer _sessions;
    private readonly AuditTrail _audit;

    public LoginCommandHandler(IApplicationDbContext context, IUserAccounts accounts, SessionIssuer sessions, AuditTrail audit)
    {
        _context = context;
        _accounts = accounts;
        _sessions = sessions;
        _audit = audit;
    }

    /// <summary>Failed login: platform line (no shop), masked identifier, a reason code. Never the password.</summary>
    private Task AuditFailureAsync(LoginCommand request, string? userId, string? maskedIdentifier, string reason, CancellationToken ct) =>
        _audit.WriteNowAsync(
            new AuditEntry(AuditActions.LoginFailed, userId, maskedIdentifier, request.IpAddress,
                NewValues: AuditTrail.Details(new { reason })),
            ct);

    public async Task<IssuedSession> Handle(LoginCommand request, CancellationToken cancellationToken)
    {
        var identifier = request.Identifier.Trim();
        var email = identifier.Contains('@') ? ContactNormalizer.NormalizeEmail(identifier) : null;
        var phone = email is null ? ContactNormalizer.NormalizePhone(identifier) : null;

        var masked = email is not null ? ContactMasking.Mask(VerificationChannel.Email, email)
            : phone is not null ? ContactMasking.Mask(VerificationChannel.Sms, phone)
            : null;

        if (email is null && phone is null)
        {
            await AuditFailureAsync(request, null, null, "invalid-identifier", cancellationToken);
            throw new AuthenticationFailedException(InvalidCredentialsMessage);
        }

        var check = await _accounts.CheckCredentialsAsync(email, phone, request.Password, cancellationToken);

        switch (check.Status)
        {
            case CredentialStatus.Invalid:
            case CredentialStatus.LockedOut:
                var reason = check.UserId is null ? "unknown-account"
                    : check.Status == CredentialStatus.LockedOut && !check.LockoutStarted ? "locked-out"
                    : "wrong-password";
                await AuditFailureAsync(request, check.UserId, masked, reason, cancellationToken);

                if (check.LockoutStarted)
                {
                    await _audit.WriteNowAsync(
                        new AuditEntry(AuditActions.AccountLocked, check.UserId, masked, request.IpAddress), cancellationToken);
                }

                throw new AuthenticationFailedException(InvalidCredentialsMessage);
            case CredentialStatus.Disabled:
                await AuditFailureAsync(request, check.UserId, masked, "account-disabled", cancellationToken);
                // Only reached with the RIGHT password, so it reveals nothing to an attacker.
                throw new AccessDeniedException("Ce compte est désactivé.");
        }

        var userId = check.UserId!;
        var account = await _accounts.GetAccountAsync(userId, cancellationToken)
                      ?? throw new AuthenticationFailedException(InvalidCredentialsMessage);

        int? storeId = null;

        if (account.Kind == UserKind.Staff)
        {
            // Which shop to open: the user's oldest ACTIVE membership. An account may belong to several
            // shops later (a "switch shop" endpoint would issue a new token after the same check).
            storeId = await _context.StoreMembers
                .IgnoreQueryFilters(TenantFilter) // this user's own memberships, across shops
                .Where(m => m.UserId == userId && m.Status == MemberStatus.Active)
                .OrderBy(m => m.JoinedAt)
                .Select(m => (int?)m.StoreId)
                .FirstOrDefaultAsync(cancellationToken);

            if (storeId is null)
            {
                await AuditFailureAsync(request, userId, masked, "no-active-shop", cancellationToken);
                throw new AccessDeniedException("Aucune boutique active n'est associée à ce compte.");
            }
        }

        // PlatformAdmin (Super Admin): platform session, no shop.
        var session = await _sessions.IssueAsync(userId, storeId, request.IpAddress, cancellationToken);

        // Tied to the shop, so its Owner/Admin can see their team's logins (audit.read).
        await _audit.WriteNowAsync(
            new AuditEntry(AuditActions.LoginSucceeded, userId, account.Email ?? account.Phone, request.IpAddress, storeId),
            cancellationToken);

        return session;
    }
}

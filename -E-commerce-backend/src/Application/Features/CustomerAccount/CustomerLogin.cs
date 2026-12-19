using CleanArchitecture.Application.Common.Auditing;
using CleanArchitecture.Application.Common.Exceptions;
using CleanArchitecture.Application.Common.Interfaces;
using CleanArchitecture.Application.Features.Auth.Common;
using CleanArchitecture.Domain.Common;
using CleanArchitecture.Domain.Constants;
using CleanArchitecture.Domain.Enums;

namespace CleanArchitecture.Application.Features.CustomerAccount;

/// <summary>
/// Customer login on a storefront: email OR phone + password. Only the customers of the shop of the address
/// are searched, so a merchant's staff account or a customer of another shop cannot log in here.
/// </summary>
public sealed record CustomerLoginCommand(string Identifier, string Password) : IRequest<IssuedCustomerSession>;

public sealed class CustomerLoginCommandValidator : AbstractValidator<CustomerLoginCommand>
{
    public CustomerLoginCommandValidator()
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

public sealed class CustomerLoginCommandHandler : IRequestHandler<CustomerLoginCommand, IssuedCustomerSession>
{
    /// <summary>Same answer for unknown account, wrong password and locked account: no account enumeration.</summary>
    public const string InvalidCredentialsMessage =
        "Identifiant ou mot de passe incorrect. Après 5 échecs, le compte est bloqué 15 minutes.";

    private readonly IApplicationDbContext _context;
    private readonly ITenantContext _tenant;
    private readonly IUserAccounts _accounts;
    private readonly CustomerSessionIssuer _sessions;
    private readonly AuditTrail _audit;

    public CustomerLoginCommandHandler(
        IApplicationDbContext context, ITenantContext tenant, IUserAccounts accounts, CustomerSessionIssuer sessions, AuditTrail audit)
    {
        _context = context;
        _tenant = tenant;
        _accounts = accounts;
        _sessions = sessions;
        _audit = audit;
    }

    private Task AuditFailureAsync(int storeId, string? userId, string? masked, string reason, CancellationToken ct) =>
        _audit.WriteNowAsync(
            new AuditEntry(AuditActions.LoginFailed, userId, masked, IpAddress: null, storeId,
                NewValues: AuditTrail.Details(new { reason, customer = true })),
            ct);

    public async Task<IssuedCustomerSession> Handle(CustomerLoginCommand request, CancellationToken cancellationToken)
    {
        var storeId = _tenant.RequiredStoreId;
        var identifier = request.Identifier.Trim();
        var email = identifier.Contains('@') ? ContactNormalizer.NormalizeEmail(identifier) : null;
        var phone = email is null ? ContactNormalizer.NormalizePhone(identifier) : null;

        var masked = email is not null ? ContactMasking.Mask(VerificationChannel.Email, email)
            : phone is not null ? ContactMasking.Mask(VerificationChannel.Sms, phone)
            : null;

        // Tenant-filtered: customers of THIS shop only.
        var customer = email is null && phone is null
            ? null
            : await _context.Customers.AsNoTracking()
                .Where(c => (email != null && c.Email == email) || (phone != null && c.Phone == phone))
                .Select(c => new { c.UserId, c.IsBlocked })
                .FirstOrDefaultAsync(cancellationToken);

        // Always runs (dummy hash when the customer is unknown): same answer time.
        var check = await _accounts.CheckCustomerPasswordAsync(customer?.UserId, request.Password, cancellationToken);

        switch (check.Status)
        {
            case CredentialStatus.Invalid:
            case CredentialStatus.LockedOut:
                var reason = check.UserId is null ? "unknown-account"
                    : check.Status == CredentialStatus.LockedOut && !check.LockoutStarted ? "locked-out"
                    : "wrong-password";
                await AuditFailureAsync(storeId, check.UserId, masked, reason, cancellationToken);

                if (check.LockoutStarted)
                {
                    await _audit.WriteNowAsync(
                        new AuditEntry(AuditActions.AccountLocked, check.UserId, masked, IpAddress: null, storeId), cancellationToken);
                }

                throw new AuthenticationFailedException(InvalidCredentialsMessage);
            case CredentialStatus.Disabled:
                await AuditFailureAsync(storeId, check.UserId, masked, "account-disabled", cancellationToken);
                // Only reached with the RIGHT password, so it reveals nothing to an attacker.
                throw new AccessDeniedException("Ce compte est désactivé.");
        }

        if (customer!.IsBlocked)
        {
            await AuditFailureAsync(storeId, check.UserId, masked, "customer-blocked", cancellationToken);
            throw new AccessDeniedException(CustomerSessionIssuer.BlockedMessage);
        }

        var session = await _sessions.IssueAsync(check.UserId!, cancellationToken);

        await _audit.WriteNowAsync(
            new AuditEntry(AuditActions.LoginSucceeded, check.UserId, masked, IpAddress: null, storeId), cancellationToken);

        return session;
    }
}

/// <summary>
/// New customer access token from the customer refresh cookie (rotated every time). The session must belong to a
/// customer of the shop of the address: a token from another shop or a staff session is refused and closed.
/// </summary>
public sealed record RefreshCustomerSessionCommand(string? RefreshToken) : IRequest<IssuedCustomerSession>;

public sealed class RefreshCustomerSessionCommandHandler : IRequestHandler<RefreshCustomerSessionCommand, IssuedCustomerSession>
{
    public const string ExpiredMessage = "Votre session a expiré. Veuillez vous reconnecter.";

    private readonly ITenantContext _tenant;
    private readonly IRefreshTokenService _refreshTokens;
    private readonly IUserAccounts _accounts;
    private readonly CustomerSessionIssuer _sessions;
    private readonly IClientInfo _client;
    private readonly AuditTrail _audit;

    public RefreshCustomerSessionCommandHandler(
        ITenantContext tenant, IRefreshTokenService refreshTokens, IUserAccounts accounts,
        CustomerSessionIssuer sessions, IClientInfo client, AuditTrail audit)
    {
        _tenant = tenant;
        _refreshTokens = refreshTokens;
        _accounts = accounts;
        _sessions = sessions;
        _client = client;
        _audit = audit;
    }

    private async Task<AuthenticationFailedException> RevokeAllAsync(string userId, string reason, CancellationToken ct)
    {
        await _refreshTokens.RevokeAllForUserAsync(userId, reason, ct);
        await _audit.WriteNowAsync(
            new AuditEntry(AuditActions.SessionsRevoked, userId, UserName: null, IpAddress: null, _tenant.StoreId,
                NewValues: AuditTrail.Details(new { reason })),
            ct);
        return new AuthenticationFailedException(ExpiredMessage);
    }

    public async Task<IssuedCustomerSession> Handle(RefreshCustomerSessionCommand request, CancellationToken cancellationToken)
    {
        var storeId = _tenant.RequiredStoreId;

        if (string.IsNullOrWhiteSpace(request.RefreshToken))
        {
            throw new AuthenticationFailedException(ExpiredMessage);
        }

        var rotation = await _refreshTokens.RotateAsync(request.RefreshToken, _client.IpAddress, cancellationToken);
        if (!rotation.Succeeded)
        {
            if (rotation.Failure == RefreshFailure.Reused)
            {
                // Security event: an old token came back (possible theft). Every session was revoked.
                await _audit.WriteNowAsync(
                    new AuditEntry(AuditActions.RefreshTokenReused, rotation.UserId, UserName: null, IpAddress: null, storeId),
                    cancellationToken);
            }

            throw new AuthenticationFailedException(ExpiredMessage);
        }

        var userId = rotation.UserId!;
        var account = await _accounts.GetAccountAsync(userId, cancellationToken);

        if (account is null || account.IsDisabled)
        {
            throw await RevokeAllAsync(userId, "account-disabled", cancellationToken);
        }

        if (account.Kind != UserKind.Customer || rotation.StoreId != storeId)
        {
            // Not a customer session of THIS shop: the new token is closed at once, and nothing is issued.
            await _refreshTokens.RevokeAsync(rotation.NewToken!.Token, "wrong-storefront", cancellationToken);
            throw new AuthenticationFailedException(ExpiredMessage);
        }

        try
        {
            return await _sessions.IssueAsync(userId, cancellationToken, rotation.NewToken);
        }
        catch (AccessDeniedException)
        {
            // Customer blocked (or removed) since login: the session ends.
            throw await RevokeAllAsync(userId, "customer-inactive", cancellationToken);
        }
    }
}

/// <summary>The signed-in customer's own profile (Espace Client).</summary>
public sealed record GetMyCustomerProfileQuery : IRequest<CustomerProfileDto>;

public sealed class GetMyCustomerProfileQueryHandler : IRequestHandler<GetMyCustomerProfileQuery, CustomerProfileDto>
{
    private readonly CurrentCustomer _currentCustomer;

    public GetMyCustomerProfileQueryHandler(CurrentCustomer currentCustomer)
    {
        _currentCustomer = currentCustomer;
    }

    public async Task<CustomerProfileDto> Handle(GetMyCustomerProfileQuery request, CancellationToken cancellationToken) =>
        CustomerProfileDto.From(await _currentCustomer.GetAsync(cancellationToken));
}

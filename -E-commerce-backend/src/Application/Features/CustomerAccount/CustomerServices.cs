using CleanArchitecture.Application.Common.Exceptions;
using CleanArchitecture.Application.Common.Interfaces;
using CleanArchitecture.Domain.Constants;
using CleanArchitecture.Domain.Entities;
using CleanArchitecture.Domain.Enums;

namespace CleanArchitecture.Application.Features.CustomerAccount;

/// <summary>
/// Opens a session for a customer of the CURRENT shop, i.e. the shop of the request address (never an id sent by
/// the browser). The access token carries that shop; the tenant resolver re-checks on every request that the
/// account is still a non-blocked customer of it.
/// </summary>
public sealed class CustomerSessionIssuer
{
    public const string BlockedMessage = "Ce compte client est bloqué. Contactez la boutique.";

    private readonly IApplicationDbContext _context;
    private readonly ITenantContext _tenant;
    private readonly IAccessTokenService _accessTokens;
    private readonly IRefreshTokenService _refreshTokens;
    private readonly IClientInfo _client;

    public CustomerSessionIssuer(
        IApplicationDbContext context, ITenantContext tenant, IAccessTokenService accessTokens,
        IRefreshTokenService refreshTokens, IClientInfo client)
    {
        _context = context;
        _tenant = tenant;
        _accessTokens = accessTokens;
        _refreshTokens = refreshTokens;
        _client = client;
    }

    /// <param name="refreshToken">The rotated token on refresh; null to open a new session.</param>
    public async Task<IssuedCustomerSession> IssueAsync(
        string userId, CancellationToken cancellationToken, IssuedRefreshToken? refreshToken = null)
    {
        var storeId = _tenant.RequiredStoreId;

        // Tenant-filtered: only a customer of THIS shop is found.
        var customer = await _context.Customers.AsNoTracking()
                           .FirstOrDefaultAsync(c => c.UserId == userId, cancellationToken)
                       ?? throw new AccessDeniedException("Ce compte n'est pas un compte client de cette boutique.");

        if (customer.IsBlocked)
        {
            throw new AccessDeniedException(BlockedMessage);
        }

        // A customer has no platform role.
        var accessToken = _accessTokens.Create(userId, storeId, []);
        refreshToken ??= await _refreshTokens.IssueAsync(userId, storeId, _client.IpAddress, cancellationToken);

        return new IssuedCustomerSession(
            new CustomerSessionDto(accessToken.Token, accessToken.ExpiresAt, CustomerProfileDto.From(customer)),
            refreshToken);
    }
}

/// <summary>
/// The customer making the current request (Espace Client). The tenant resolver has already checked that the
/// token's shop is the shop of the address; here the signed-in account must be a non-blocked customer of it
/// (a merchant's staff account is refused).
/// </summary>
public sealed class CurrentCustomer
{
    public const string CustomersOnlyMessage = "Cet espace est réservé aux clients de la boutique.";

    private readonly IUser _user;
    private readonly IApplicationDbContext _context;

    public CurrentCustomer(IUser user, IApplicationDbContext context)
    {
        _user = user;
        _context = context;
    }

    public async Task<Customer> GetAsync(CancellationToken cancellationToken)
    {
        var userId = _user.Id ?? throw new AuthenticationFailedException("Veuillez vous connecter.");

        // Tenant-filtered: a customer of another shop is never found.
        var customer = await _context.Customers.FirstOrDefaultAsync(c => c.UserId == userId, cancellationToken);

        if (customer is null || customer.IsBlocked)
        {
            throw new AccessDeniedException(CustomersOnlyMessage);
        }

        return customer;
    }
}

/// <summary>Why a code is sent to a customer.</summary>
public enum CustomerCodePurpose
{
    SignUp = 1,
    PasswordReset = 2,
}

/// <summary>Sends the customer's 6-digit codes, signed with the SHOP's name (the customer does not know TuniShop).</summary>
public sealed class CustomerCodeSender
{
    private readonly IEmailSender _email;
    private readonly ISmsSender _sms;
    private readonly IApplicationDbContext _context;
    private readonly ITenantContext _tenant;

    public CustomerCodeSender(IEmailSender email, ISmsSender sms, IApplicationDbContext context, ITenantContext tenant)
    {
        _email = email;
        _sms = sms;
        _context = context;
        _tenant = tenant;
    }

    public Task SendSignUpCodeAsync(VerificationChannel channel, string destination, string code, CancellationToken cancellationToken) =>
        SendAsync(channel, destination, code, CustomerCodePurpose.SignUp, cancellationToken);

    public async Task SendAsync(
        VerificationChannel channel, string destination, string code, CustomerCodePurpose purpose, CancellationToken cancellationToken)
    {
        var storeId = _tenant.RequiredStoreId;
        var shopName = await _context.Stores.Where(s => s.Id == storeId).Select(s => s.Name).FirstAsync(cancellationToken);
        var minutes = (int)(purpose == CustomerCodePurpose.SignUp
            ? RegistrationPolicy.CodeLifetime
            : PasswordResetPolicy.CodeLifetime).TotalMinutes;
        var action = purpose == CustomerCodePurpose.SignUp
            ? "créer votre compte client"
            : "réinitialiser votre mot de passe";

        if (channel == VerificationChannel.Email)
        {
            var body =
                $"Bonjour,\n\nVotre code pour {action} {shopName} est : {code}\n" +
                $"Il est valable {minutes} minutes et ne peut être utilisé qu'une seule fois.\n\n" +
                $"Si vous n'êtes pas à l'origine de cette demande, ignorez ce message.\n\n{shopName}";

            await _email.SendAsync(destination, $"Votre code {shopName}", body, cancellationToken);
            return;
        }

        await _sms.SendAsync(destination, $"{shopName} : votre code pour {action} est {code} (valable {minutes} min).", cancellationToken);
    }
}

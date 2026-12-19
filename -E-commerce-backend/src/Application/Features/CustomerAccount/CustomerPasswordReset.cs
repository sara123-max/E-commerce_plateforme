using CleanArchitecture.Application.Common.Auditing;
using CleanArchitecture.Application.Common.Exceptions;
using CleanArchitecture.Application.Common.Interfaces;
using CleanArchitecture.Application.Common.Security;
using CleanArchitecture.Application.Features.Auth.Common;
using CleanArchitecture.Application.Features.Auth.PasswordReset;
using CleanArchitecture.Domain.Common;
using CleanArchitecture.Domain.Constants;
using CleanArchitecture.Domain.Entities;
using CleanArchitecture.Domain.Enums;
using Microsoft.Extensions.Logging;

namespace CleanArchitecture.Application.Features.CustomerAccount;

/// <summary>
/// "Mot de passe oublié" on a storefront: a 6-digit code sent by email OR SMS, in the shop's name (D27, proposed).
/// Only the customers of the shop of the address are searched. The answer is IDENTICAL whether the account
/// exists or not (no account enumeration).
/// </summary>
public sealed record CustomerForgotPasswordCommand(string Identifier) : IRequest<CustomerForgotPasswordResponse>;

/// <summary>The channel only reflects what the customer typed (email or phone), never whether an account exists.</summary>
public sealed record CustomerForgotPasswordResponse(VerificationChannel Channel, string Message);

public sealed class CustomerForgotPasswordCommandValidator : AbstractValidator<CustomerForgotPasswordCommand>
{
    public CustomerForgotPasswordCommandValidator()
    {
        RuleFor(x => x.Identifier)
            .NotEmpty().WithMessage("Indiquez votre adresse e-mail ou votre numéro de téléphone.")
            .MaximumLength(256)
            .OverridePropertyName("identifier");
    }
}

/// <summary>Finds the customer of the CURRENT shop (tenant filter) using this email or phone.</summary>
internal static class CustomerLookup
{
    public sealed record Found(string UserId, bool IsBlocked);

    public static (string? Email, string? Phone) Parse(string identifier)
    {
        var trimmed = identifier.Trim();
        var email = trimmed.Contains('@') ? ContactNormalizer.NormalizeEmail(trimmed) : null;
        var phone = email is null ? ContactNormalizer.NormalizePhone(trimmed) : null;
        return (email, phone);
    }

    public static async Task<Found?> FindAsync(
        IApplicationDbContext context, string? email, string? phone, CancellationToken cancellationToken) =>
        email is null && phone is null
            ? null
            : await context.Customers.AsNoTracking()
                .Where(c => (email != null && c.Email == email) || (phone != null && c.Phone == phone))
                .Select(c => new Found(c.UserId, c.IsBlocked))
                .FirstOrDefaultAsync(cancellationToken);
}

public sealed class CustomerForgotPasswordCommandHandler : IRequestHandler<CustomerForgotPasswordCommand, CustomerForgotPasswordResponse>
{
    private readonly IApplicationDbContext _context;
    private readonly ITenantContext _tenant;
    private readonly IUserAccounts _accounts;
    private readonly ICodeHasher _codeHasher;
    private readonly CustomerCodeSender _sender;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<CustomerForgotPasswordCommandHandler> _logger;
    private readonly AuditTrail _audit;

    public CustomerForgotPasswordCommandHandler(
        IApplicationDbContext context, ITenantContext tenant, IUserAccounts accounts, ICodeHasher codeHasher,
        CustomerCodeSender sender, TimeProvider timeProvider, ILogger<CustomerForgotPasswordCommandHandler> logger,
        AuditTrail audit)
    {
        _context = context;
        _tenant = tenant;
        _accounts = accounts;
        _codeHasher = codeHasher;
        _sender = sender;
        _timeProvider = timeProvider;
        _logger = logger;
        _audit = audit;
    }

    public async Task<CustomerForgotPasswordResponse> Handle(CustomerForgotPasswordCommand request, CancellationToken cancellationToken)
    {
        var storeId = _tenant.RequiredStoreId;
        var (email, phone) = CustomerLookup.Parse(request.Identifier);

        var response = email is not null
            ? new CustomerForgotPasswordResponse(VerificationChannel.Email,
                "Si un compte client correspond à cette adresse, un code de réinitialisation vient de vous être envoyé par e-mail.")
            : new CustomerForgotPasswordResponse(VerificationChannel.Sms,
                "Si un compte client correspond à ce numéro, un code de réinitialisation vient de vous être envoyé par SMS.");

        if (email is null && phone is null)
        {
            return response;
        }

        var customer = await CustomerLookup.FindAsync(_context, email, phone, cancellationToken);
        var account = customer is null ? null : await _accounts.GetAccountAsync(customer.UserId, cancellationToken);
        var accountFound = customer is not null && !customer.IsBlocked && account is not null && !account.IsDisabled;

        // Logged in both cases (internal only, the answer stays the same): many requests for unknown contacts
        // are a sign of account probing.
        await _audit.WriteNowAsync(
            new AuditEntry(
                AuditActions.PasswordResetRequested, accountFound ? customer!.UserId : null,
                ContactMasking.Mask(response.Channel, (email ?? phone)!), IpAddress: null, storeId,
                NewValues: AuditTrail.Details(new { channel = response.Channel.ToString(), accountFound, customer = true })),
            cancellationToken);

        if (!accountFound)
        {
            return response; // same answer: the caller cannot learn whether the account exists
        }

        var userId = customer!.UserId;
        var now = _timeProvider.GetUtcNow();

        var openCodes = await _context.PasswordResetCodes
            .Where(c => c.UserId == userId && c.UsedAt == null)
            .ToListAsync(cancellationToken);

        if (openCodes.Any(c => !c.AllowsNewCode(now)))
        {
            return response; // 60-second cooldown: no new message, same answer
        }

        foreach (var open in openCodes)
        {
            open.Invalidate(now);
        }

        var code = SecureTokens.NewNumericCode();
        _context.PasswordResetCodes.Add(
            PasswordResetCode.Create(userId, _codeHasher.Hash(code, ForgotPasswordCommandHandler.CodeSalt(userId)), now));
        await _context.SaveChangesAsync(cancellationToken);

        try
        {
            await _sender.SendAsync(response.Channel, (email ?? phone)!, code, CustomerCodePurpose.PasswordReset, cancellationToken);
        }
        catch (MessageDeliveryUnavailableException)
        {
            // Never reveal (by an error) that this account exists. Logged for the operators, without the contact.
            _logger.LogWarning("Customer password reset code NOT sent for user {UserId}: no email/SMS provider configured.", userId);
        }

        return response;
    }
}

/// <summary>New password with the code received by email or SMS. Closes every open session of the customer.</summary>
public sealed record CustomerResetPasswordCommand(string Identifier, string Code, string NewPassword, string ConfirmPassword) : IRequest;

public sealed class CustomerResetPasswordCommandValidator : AbstractValidator<CustomerResetPasswordCommand>
{
    public CustomerResetPasswordCommandValidator()
    {
        RuleFor(x => x.Identifier)
            .NotEmpty().WithMessage("Indiquez votre adresse e-mail ou votre numéro de téléphone.")
            .MaximumLength(256)
            .OverridePropertyName("identifier");
        RuleFor(x => x.Code).Matches("^[0-9]{6}$").WithMessage("Le code doit contenir 6 chiffres.").OverridePropertyName("code");
        RuleFor(x => x.NewPassword).NotEmpty().WithMessage("Le nouveau mot de passe est obligatoire.").MaximumLength(128)
            .OverridePropertyName("newPassword");
        RuleFor(x => x.ConfirmPassword).Equal(x => x.NewPassword).WithMessage("Les mots de passe ne correspondent pas.")
            .OverridePropertyName("confirmPassword");
    }
}

public sealed class CustomerResetPasswordCommandHandler : IRequestHandler<CustomerResetPasswordCommand>
{
    /// <summary>Same message for unknown contact, wrong, expired or blocked code (no account enumeration).</summary>
    public const string InvalidCodeMessage = "Code incorrect ou expiré. Vérifiez-le ou demandez un nouveau code.";

    private readonly IApplicationDbContext _context;
    private readonly ITenantContext _tenant;
    private readonly IUserAccounts _accounts;
    private readonly IPasswordService _passwords;
    private readonly ICodeHasher _codeHasher;
    private readonly IRefreshTokenService _refreshTokens;
    private readonly TimeProvider _timeProvider;
    private readonly AuditTrail _audit;

    public CustomerResetPasswordCommandHandler(
        IApplicationDbContext context, ITenantContext tenant, IUserAccounts accounts, IPasswordService passwords,
        ICodeHasher codeHasher, IRefreshTokenService refreshTokens, TimeProvider timeProvider, AuditTrail audit)
    {
        _context = context;
        _tenant = tenant;
        _accounts = accounts;
        _passwords = passwords;
        _codeHasher = codeHasher;
        _refreshTokens = refreshTokens;
        _timeProvider = timeProvider;
        _audit = audit;
    }

    private AuditEntry Failure(string? userId, string? masked, string reason) =>
        new(AuditActions.PasswordResetFailed, userId, masked, IpAddress: null, _tenant.StoreId,
            NewValues: AuditTrail.Details(new { method = "code", reason, customer = true }));

    public async Task Handle(CustomerResetPasswordCommand request, CancellationToken cancellationToken)
    {
        // Password rules first, so a weak password does not waste an attempt on the code.
        var passwordErrors = await _passwords.ValidateAsync(request.NewPassword);
        if (passwordErrors.Count > 0)
        {
            throw AuthErrors.Field("newPassword", [.. passwordErrors]);
        }

        var (email, phone) = CustomerLookup.Parse(request.Identifier);
        var masked = email is not null ? ContactMasking.Mask(VerificationChannel.Email, email)
            : phone is not null ? ContactMasking.Mask(VerificationChannel.Sms, phone)
            : null;

        var customer = await CustomerLookup.FindAsync(_context, email, phone, cancellationToken);
        var account = customer is null ? null : await _accounts.GetAccountAsync(customer.UserId, cancellationToken);
        if (customer is null || customer.IsBlocked || account is null || account.IsDisabled)
        {
            await _audit.WriteNowAsync(Failure(null, masked, "unknown-account"), cancellationToken);
            throw AuthErrors.Field("code", InvalidCodeMessage);
        }

        var challenge = await _context.PasswordResetCodes
            .Where(c => c.UserId == customer.UserId && c.UsedAt == null)
            .OrderByDescending(c => c.CreatedAt)
            .FirstOrDefaultAsync(cancellationToken);

        if (challenge is null)
        {
            await _audit.WriteNowAsync(Failure(customer.UserId, masked, "no-active-code"), cancellationToken);
            throw AuthErrors.Field("code", InvalidCodeMessage);
        }

        var check = challenge.Verify(
            _codeHasher.Hash(request.Code, ForgotPasswordCommandHandler.CodeSalt(customer.UserId)), _timeProvider.GetUtcNow());

        if (check != CodeCheckResult.Verified)
        {
            _audit.Add(Failure(customer.UserId, masked, check.ToString())); // the code itself is never recorded
            await _context.SaveChangesAsync(cancellationToken); // keeps the attempt counter
            throw AuthErrors.Field("code", InvalidCodeMessage);
        }

        var result = await _accounts.ResetPasswordAfterCodeCheckAsync(customer.UserId, request.NewPassword);
        if (!result.Succeeded)
        {
            throw AuthErrors.Field("newPassword", [.. result.PasswordErrors]);
        }

        _audit.Add(new AuditEntry(AuditActions.PasswordResetCompleted, customer.UserId, masked, IpAddress: null, _tenant.StoreId,
            NewValues: AuditTrail.Details(new { method = "code", customer = true })));
        await _context.SaveChangesAsync(cancellationToken); // the code is now used

        // Anyone who knew the old password is logged out everywhere.
        await _refreshTokens.RevokeAllForUserAsync(customer.UserId, "password-reset", cancellationToken);
    }
}

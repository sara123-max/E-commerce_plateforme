using CleanArchitecture.Application.Common.Auditing;
using CleanArchitecture.Domain.Constants;
using CleanArchitecture.Application.Common.Exceptions;
using CleanArchitecture.Application.Common.Interfaces;
using CleanArchitecture.Application.Common.Security;
using CleanArchitecture.Application.Features.Auth.Common;
using CleanArchitecture.Domain.Common;
using CleanArchitecture.Domain.Entities;
using CleanArchitecture.Domain.Enums;
using Microsoft.Extensions.Logging;

namespace CleanArchitecture.Application.Features.Auth.PasswordReset;

/// <summary>
/// "Mot de passe oublié" (US-005, D17): email → reset LINK; phone → 6-digit SMS CODE.
/// The answer is IDENTICAL whether the account exists or not (no account enumeration).
/// </summary>
public sealed record ForgotPasswordCommand(string Identifier) : IRequest<ForgotPasswordResponse>;

/// <summary>The channel only reflects what the user typed (email or phone), never whether an account exists.</summary>
public sealed record ForgotPasswordResponse(VerificationChannel Channel, string Message);

public sealed class ForgotPasswordCommandValidator : AbstractValidator<ForgotPasswordCommand>
{
    public ForgotPasswordCommandValidator()
    {
        RuleFor(x => x.Identifier)
            .NotEmpty().WithMessage("Indiquez votre adresse e-mail ou votre numéro de téléphone.")
            .MaximumLength(256)
            .OverridePropertyName("identifier");
    }
}

public sealed class ForgotPasswordCommandHandler : IRequestHandler<ForgotPasswordCommand, ForgotPasswordResponse>
{
    internal static string CodeSalt(string userId) => "password-reset:" + userId;

    private readonly IApplicationDbContext _context;
    private readonly IUserAccounts _accounts;
    private readonly ICodeHasher _codeHasher;
    private readonly VerificationCodeSender _sender;
    private readonly IFrontendUrls _frontendUrls;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<ForgotPasswordCommandHandler> _logger;
    private readonly AuditTrail _audit;

    public ForgotPasswordCommandHandler(
        IApplicationDbContext context,
        IUserAccounts accounts,
        ICodeHasher codeHasher,
        VerificationCodeSender sender,
        IFrontendUrls frontendUrls,
        TimeProvider timeProvider,
        ILogger<ForgotPasswordCommandHandler> logger,
        AuditTrail audit)
    {
        _context = context;
        _accounts = accounts;
        _codeHasher = codeHasher;
        _sender = sender;
        _frontendUrls = frontendUrls;
        _timeProvider = timeProvider;
        _logger = logger;
        _audit = audit;
    }

    public async Task<ForgotPasswordResponse> Handle(ForgotPasswordCommand request, CancellationToken cancellationToken)
    {
        var identifier = request.Identifier.Trim();
        var email = identifier.Contains('@') ? ContactNormalizer.NormalizeEmail(identifier) : null;
        var phone = email is null ? ContactNormalizer.NormalizePhone(identifier) : null;

        var response = email is not null
            ? new ForgotPasswordResponse(VerificationChannel.Email,
                "Si un compte correspond à cette adresse, un lien de réinitialisation vient de vous être envoyé.")
            : new ForgotPasswordResponse(VerificationChannel.Sms,
                "Si un compte correspond à ce numéro, un code de réinitialisation vient de vous être envoyé par SMS.");

        if (email is null && phone is null)
        {
            return response;
        }

        var account = await _accounts.FindStaffByContactAsync(email, phone, cancellationToken);
        var accountFound = account is not null && !account.IsDisabled;

        // Logged in both cases (internal only, the answer stays the same): repeated requests for unknown
        // contacts are a sign of account probing.
        await _audit.WriteNowAsync(
            new AuditEntry(
                AuditActions.PasswordResetRequested, accountFound ? account!.Id : null,
                ContactMasking.Mask(response.Channel, (email ?? phone)!), IpAddress: null,
                NewValues: AuditTrail.Details(new { channel = response.Channel.ToString(), accountFound })),
            cancellationToken);

        if (account is null || account.IsDisabled)
        {
            return response; // same answer: the caller cannot learn whether the account exists
        }

        try
        {
            if (email is not null)
            {
                var token = await _accounts.CreatePasswordResetTokenAsync(account.Id);
                await _sender.SendPasswordResetLinkAsync(email, _frontendUrls.PasswordReset(account.Id, token), cancellationToken);
            }
            else
            {
                await SendSmsCodeAsync(account.Id, phone!, cancellationToken);
            }
        }
        catch (MessageDeliveryUnavailableException)
        {
            // Never reveal (by an error) that this account exists. Logged for the operators, without the contact.
            _logger.LogWarning("Password reset message NOT sent for user {UserId}: no email/SMS provider configured.", account.Id);
        }

        return response;
    }

    private async Task SendSmsCodeAsync(string userId, string phone, CancellationToken cancellationToken)
    {
        var now = _timeProvider.GetUtcNow();

        var openCodes = await _context.PasswordResetCodes
            .Where(c => c.UserId == userId && c.UsedAt == null)
            .ToListAsync(cancellationToken);

        if (openCodes.Any(c => !c.AllowsNewCode(now)))
        {
            return; // cooldown: no new SMS, same answer
        }

        foreach (var open in openCodes)
        {
            open.Invalidate(now);
        }

        var code = SecureTokens.NewNumericCode();
        _context.PasswordResetCodes.Add(PasswordResetCode.Create(userId, _codeHasher.Hash(code, CodeSalt(userId)), now));
        await _context.SaveChangesAsync(cancellationToken);

        await _sender.SendAsync(VerificationChannel.Sms, phone, code, VerificationPurpose.PasswordReset, cancellationToken);
    }
}

using CleanArchitecture.Application.Common.Auditing;
using CleanArchitecture.Domain.Constants;
using CleanArchitecture.Application.Common.Interfaces;
using CleanArchitecture.Application.Features.Auth.Common;
using CleanArchitecture.Domain.Common;
using CleanArchitecture.Domain.Enums;

namespace CleanArchitecture.Application.Features.Auth.PasswordReset;

/// <summary>New password from the EMAIL LINK (uid + token). Closes every open session of the account.</summary>
public sealed record ResetPasswordCommand(string UserId, string Token, string NewPassword, string ConfirmPassword) : IRequest;

public sealed class ResetPasswordCommandValidator : AbstractValidator<ResetPasswordCommand>
{
    public ResetPasswordCommandValidator()
    {
        RuleFor(x => x.UserId).NotEmpty().WithMessage(ResetPasswordCommandHandler.InvalidLinkMessage).OverridePropertyName("token");
        RuleFor(x => x.Token).NotEmpty().WithMessage(ResetPasswordCommandHandler.InvalidLinkMessage).OverridePropertyName("token");
        RuleFor(x => x.NewPassword).NotEmpty().WithMessage("Le nouveau mot de passe est obligatoire.").MaximumLength(128)
            .OverridePropertyName("newPassword");
        RuleFor(x => x.ConfirmPassword).Equal(x => x.NewPassword).WithMessage("Les mots de passe ne correspondent pas.")
            .OverridePropertyName("confirmPassword");
    }
}

public sealed class ResetPasswordCommandHandler : IRequestHandler<ResetPasswordCommand>
{
    public const string InvalidLinkMessage = "Ce lien est invalide ou a expiré. Faites une nouvelle demande.";

    private readonly IUserAccounts _accounts;
    private readonly IRefreshTokenService _refreshTokens;
    private readonly AuditTrail _audit;

    public ResetPasswordCommandHandler(IUserAccounts accounts, IRefreshTokenService refreshTokens, AuditTrail audit)
    {
        _accounts = accounts;
        _refreshTokens = refreshTokens;
        _audit = audit;
    }

    public async Task Handle(ResetPasswordCommand request, CancellationToken cancellationToken)
    {
        var result = await _accounts.ResetPasswordWithTokenAsync(request.UserId, request.Token, request.NewPassword);

        if (result.InvalidToken)
        {
            // The user id comes from the link: recorded only if such an account really exists.
            var account = await _accounts.GetAccountAsync(request.UserId, cancellationToken);
            await _audit.WriteNowAsync(
                new AuditEntry(AuditActions.PasswordResetFailed, account?.Id, UserName: null, IpAddress: null,
                    NewValues: AuditTrail.Details(new { method = "link", reason = "invalid-or-expired-link" })),
                cancellationToken);
            throw AuthErrors.Field("token", InvalidLinkMessage);
        }

        if (!result.Succeeded)
        {
            throw AuthErrors.Field("newPassword", [.. result.PasswordErrors]);
        }

        // Anyone who knew the old password must be logged out everywhere.
        await _refreshTokens.RevokeAllForUserAsync(request.UserId, "password-reset", cancellationToken);
        await _audit.WriteNowAsync(
            new AuditEntry(AuditActions.PasswordResetCompleted, request.UserId, UserName: null, IpAddress: null,
                NewValues: AuditTrail.Details(new { method = "link" })),
            cancellationToken);
    }
}

/// <summary>New password with the SMS CODE (phone-only accounts, D17). Closes every open session.</summary>
public sealed record ResetPasswordWithCodeCommand(string Phone, string Code, string NewPassword, string ConfirmPassword) : IRequest;

public sealed class ResetPasswordWithCodeCommandValidator : AbstractValidator<ResetPasswordWithCodeCommand>
{
    public ResetPasswordWithCodeCommandValidator()
    {
        RuleFor(x => x.Phone).NotEmpty().WithMessage("Le numéro de téléphone est obligatoire.").OverridePropertyName("phone");
        RuleFor(x => x.Code).Matches("^[0-9]{6}$").WithMessage("Le code doit contenir 6 chiffres.").OverridePropertyName("code");
        RuleFor(x => x.NewPassword).NotEmpty().WithMessage("Le nouveau mot de passe est obligatoire.").MaximumLength(128)
            .OverridePropertyName("newPassword");
        RuleFor(x => x.ConfirmPassword).Equal(x => x.NewPassword).WithMessage("Les mots de passe ne correspondent pas.")
            .OverridePropertyName("confirmPassword");
    }
}

public sealed class ResetPasswordWithCodeCommandHandler : IRequestHandler<ResetPasswordWithCodeCommand>
{
    /// <summary>Same message for unknown number, wrong, expired or blocked code (no account enumeration).</summary>
    public const string InvalidCodeMessage = "Code incorrect ou expiré. Vérifiez-le ou demandez un nouveau code.";

    private readonly IApplicationDbContext _context;
    private readonly IUserAccounts _accounts;
    private readonly IPasswordService _passwords;
    private readonly ICodeHasher _codeHasher;
    private readonly IRefreshTokenService _refreshTokens;
    private readonly TimeProvider _timeProvider;
    private readonly AuditTrail _audit;

    public ResetPasswordWithCodeCommandHandler(
        IApplicationDbContext context,
        IUserAccounts accounts,
        IPasswordService passwords,
        ICodeHasher codeHasher,
        IRefreshTokenService refreshTokens,
        TimeProvider timeProvider,
        AuditTrail audit)
    {
        _context = context;
        _accounts = accounts;
        _passwords = passwords;
        _codeHasher = codeHasher;
        _refreshTokens = refreshTokens;
        _timeProvider = timeProvider;
        _audit = audit;
    }

    private static AuditEntry Failure(string? userId, string? maskedPhone, string reason) =>
        new(AuditActions.PasswordResetFailed, userId, maskedPhone, IpAddress: null,
            NewValues: AuditTrail.Details(new { method = "sms-code", reason }));

    public async Task Handle(ResetPasswordWithCodeCommand request, CancellationToken cancellationToken)
    {
        // Password rules first, so a weak password does not waste an attempt on the code.
        var passwordErrors = await _passwords.ValidateAsync(request.NewPassword);
        if (passwordErrors.Count > 0)
        {
            throw AuthErrors.Field("newPassword", [.. passwordErrors]);
        }

        var phone = ContactNormalizer.NormalizePhone(request.Phone);
        var masked = phone is null ? null : ContactMasking.Mask(VerificationChannel.Sms, phone);
        var account = phone is null ? null : await _accounts.FindStaffByContactAsync(null, phone, cancellationToken);
        if (account is null || account.IsDisabled)
        {
            await _audit.WriteNowAsync(Failure(null, masked, "unknown-account"), cancellationToken);
            throw AuthErrors.Field("code", InvalidCodeMessage);
        }

        var challenge = await _context.PasswordResetCodes
            .Where(c => c.UserId == account.Id && c.UsedAt == null)
            .OrderByDescending(c => c.CreatedAt)
            .FirstOrDefaultAsync(cancellationToken);

        if (challenge is null)
        {
            await _audit.WriteNowAsync(Failure(account.Id, masked, "no-active-code"), cancellationToken);
            throw AuthErrors.Field("code", InvalidCodeMessage);
        }

        var now = _timeProvider.GetUtcNow();
        var check = challenge.Verify(_codeHasher.Hash(request.Code, ForgotPasswordCommandHandler.CodeSalt(account.Id)), now);

        if (check != CodeCheckResult.Verified)
        {
            _audit.Add(Failure(account.Id, masked, check.ToString())); // the code itself is never recorded
            await _context.SaveChangesAsync(cancellationToken); // keeps the attempt counter
            throw AuthErrors.Field("code", InvalidCodeMessage);
        }

        var result = await _accounts.ResetPasswordAfterCodeCheckAsync(account.Id, request.NewPassword);
        if (!result.Succeeded)
        {
            throw AuthErrors.Field("newPassword", [.. result.PasswordErrors]);
        }

        _audit.Add(new AuditEntry(AuditActions.PasswordResetCompleted, account.Id, masked, IpAddress: null,
            NewValues: AuditTrail.Details(new { method = "sms-code" })));
        await _context.SaveChangesAsync(cancellationToken); // the code is now used
        await _refreshTokens.RevokeAllForUserAsync(account.Id, "password-reset", cancellationToken);
    }
}

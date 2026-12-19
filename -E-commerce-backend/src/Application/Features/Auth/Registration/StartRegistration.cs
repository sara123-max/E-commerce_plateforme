using CleanArchitecture.Application.Common.Auditing;
using CleanArchitecture.Domain.Constants;
using System.Text.RegularExpressions;
using CleanArchitecture.Domain.Common;
using CleanArchitecture.Domain.Entities;
using CleanArchitecture.Application.Common.Interfaces;
using CleanArchitecture.Application.Common.Security;
using CleanArchitecture.Application.Features.Auth.Common;

namespace CleanArchitecture.Application.Features.Auth.Registration;

/// <summary>Sign-up step 1: email OR phone + password. Sends a 6-digit code; creates NO account yet (D18).</summary>
public sealed record StartRegistrationCommand(string? Email, string? Phone, string Password, string ConfirmPassword)
    : IRequest<RegistrationStartedDto>;

public sealed class StartRegistrationCommandValidator : AbstractValidator<StartRegistrationCommand>
{
    private static readonly Regex EmailFormat = new(@"^[^@\s]+@[^@\s]+\.[^@\s]+$", RegexOptions.Compiled);

    public StartRegistrationCommandValidator()
    {
        RuleFor(x => x)
            .Must(x => string.IsNullOrWhiteSpace(x.Email) != string.IsNullOrWhiteSpace(x.Phone))
            .WithMessage("Indiquez soit une adresse e-mail, soit un numéro de téléphone.")
            .OverridePropertyName("contact");

        When(x => !string.IsNullOrWhiteSpace(x.Email), () =>
            RuleFor(x => x.Email)
                .MaximumLength(256).WithMessage("Adresse e-mail trop longue.")
                // Checked after trimming: "  Amina@Mail.TN " is a valid email typed with spaces.
                .Must(email => EmailFormat.IsMatch(email!.Trim())).WithMessage("Adresse e-mail invalide.")
                .OverridePropertyName("email"));

        When(x => !string.IsNullOrWhiteSpace(x.Phone), () =>
            RuleFor(x => x.Phone)
                .Must(phone => ContactNormalizer.NormalizePhone(phone) is not null)
                .WithMessage("Numéro de téléphone invalide.")
                .OverridePropertyName("phone"));

        RuleFor(x => x.Password)
            .NotEmpty().WithMessage("Le mot de passe est obligatoire.")
            .MaximumLength(128).WithMessage("Le mot de passe est trop long.")
            .OverridePropertyName("password");

        RuleFor(x => x.ConfirmPassword)
            .Equal(x => x.Password).WithMessage("Les mots de passe ne correspondent pas.")
            .OverridePropertyName("confirmPassword");
    }
}

public sealed class StartRegistrationCommandHandler : IRequestHandler<StartRegistrationCommand, RegistrationStartedDto>
{
    private readonly IApplicationDbContext _context;
    private readonly IPasswordService _passwords;
    private readonly IUserAccounts _accounts;
    private readonly ICodeHasher _codeHasher;
    private readonly VerificationCodeSender _sender;
    private readonly TimeProvider _timeProvider;
    private readonly AuditTrail _audit;

    public StartRegistrationCommandHandler(
        IApplicationDbContext context,
        IPasswordService passwords,
        IUserAccounts accounts,
        ICodeHasher codeHasher,
        VerificationCodeSender sender,
        TimeProvider timeProvider,
        AuditTrail audit)
    {
        _context = context;
        _passwords = passwords;
        _accounts = accounts;
        _codeHasher = codeHasher;
        _sender = sender;
        _timeProvider = timeProvider;
        _audit = audit;
    }

    public async Task<RegistrationStartedDto> Handle(StartRegistrationCommand request, CancellationToken cancellationToken)
    {
        var email = ContactNormalizer.NormalizeEmail(request.Email);
        var phone = ContactNormalizer.NormalizePhone(request.Phone);

        var passwordErrors = await _passwords.ValidateAsync(request.Password);
        if (passwordErrors.Count > 0)
        {
            throw AuthErrors.Field("password", [.. passwordErrors]);
        }

        if (await _accounts.StaffContactInUseAsync(email, phone, cancellationToken))
        {
            throw email is not null
                ? AuthErrors.Field("email", "Un compte existe déjà avec cette adresse e-mail.")
                : AuthErrors.Field("phone", "Un compte existe déjà avec ce numéro de téléphone.");
        }

        var now = _timeProvider.GetUtcNow();
        var passwordHash = _passwords.Hash(request.Password);
        var code = SecureTokens.NewNumericCode();

        var registration = await _context.PendingRegistrations.FirstOrDefaultAsync(
            r => r.CompletedAt == null && ((email != null && r.Email == email) || (phone != null && r.Phone == phone)),
            cancellationToken);

        if (registration is null)
        {
            var publicId = Guid.NewGuid();
            registration = PendingRegistration.Start(
                publicId, email, phone, passwordHash, _codeHasher.Hash(code, RegistrationCodes.Salt(publicId)), now);
            _context.PendingRegistrations.Add(registration);
        }
        else
        {
            // Same contact again (lost code, new password): same sign-up, cooldown and limits still apply.
            registration.Restart(passwordHash, _codeHasher.Hash(code, RegistrationCodes.Salt(registration.PublicId)), now);
        }

        _audit.Add(new AuditEntry(
            AuditActions.RegistrationStarted, UserId: null, ContactMasking.Mask(registration.Channel, registration.Destination),
            IpAddress: null, EntityType: nameof(PendingRegistration), EntityId: registration.PublicId.ToString()));

        try
        {
            await _context.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            // Two simultaneous step-1 requests for the same contact: the unique index keeps only one.
            throw AuthErrors.Field("contact", "Une inscription est déjà en cours pour ce contact. Réessayez dans un instant.");
        }

        await _sender.SendAsync(registration.Channel, registration.Destination, code, VerificationPurpose.Registration, cancellationToken);

        return RegistrationStartedDto.From(registration);
    }
}

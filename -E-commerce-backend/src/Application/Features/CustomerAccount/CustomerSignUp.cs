using System.Text.RegularExpressions;
using CleanArchitecture.Application.Common.Auditing;
using CleanArchitecture.Application.Common.Interfaces;
using CleanArchitecture.Application.Common.Security;
using CleanArchitecture.Application.Features.Auth.Common;
using CleanArchitecture.Domain.Common;
using CleanArchitecture.Domain.Constants;
using CleanArchitecture.Domain.Entities;
using CleanArchitecture.Domain.Enums;

namespace CleanArchitecture.Application.Features.CustomerAccount;

/// <summary>
/// Customer sign-up step 1 on a storefront (US-074): name, email OR phone, password. Sends a 6-digit code; creates
/// NO account yet. The shop is the one of the request address (D13: an email can be a customer of several shops).
/// </summary>
public sealed record StartCustomerSignUpCommand(string FullName, string? Email, string? Phone, string Password, string ConfirmPassword)
    : IRequest<CustomerSignUpStartedDto>;

public sealed class StartCustomerSignUpCommandValidator : AbstractValidator<StartCustomerSignUpCommand>
{
    private static readonly Regex EmailFormat = new(@"^[^@\s]+@[^@\s]+\.[^@\s]+$", RegexOptions.Compiled);

    public StartCustomerSignUpCommandValidator()
    {
        RuleFor(x => x.FullName)
            .NotEmpty().WithMessage("Le nom complet est obligatoire.")
            .MaximumLength(Customer.FullNameMaxLength).WithMessage("Le nom est trop long.")
            .OverridePropertyName("fullName");

        RuleFor(x => x)
            .Must(x => string.IsNullOrWhiteSpace(x.Email) != string.IsNullOrWhiteSpace(x.Phone))
            .WithMessage("Indiquez soit une adresse e-mail, soit un numéro de téléphone.")
            .OverridePropertyName("contact");

        When(x => !string.IsNullOrWhiteSpace(x.Email), () =>
            RuleFor(x => x.Email)
                .MaximumLength(256).WithMessage("Adresse e-mail trop longue.")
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

public sealed class StartCustomerSignUpCommandHandler : IRequestHandler<StartCustomerSignUpCommand, CustomerSignUpStartedDto>
{
    private readonly IApplicationDbContext _context;
    private readonly ITenantContext _tenant;
    private readonly IPasswordService _passwords;
    private readonly ICodeHasher _codeHasher;
    private readonly CustomerCodeSender _sender;
    private readonly TimeProvider _timeProvider;
    private readonly AuditTrail _audit;

    public StartCustomerSignUpCommandHandler(
        IApplicationDbContext context, ITenantContext tenant, IPasswordService passwords, ICodeHasher codeHasher,
        CustomerCodeSender sender, TimeProvider timeProvider, AuditTrail audit)
    {
        _context = context;
        _tenant = tenant;
        _passwords = passwords;
        _codeHasher = codeHasher;
        _sender = sender;
        _timeProvider = timeProvider;
        _audit = audit;
    }

    public async Task<CustomerSignUpStartedDto> Handle(StartCustomerSignUpCommand request, CancellationToken cancellationToken)
    {
        var storeId = _tenant.RequiredStoreId;
        var email = ContactNormalizer.NormalizeEmail(request.Email);
        var phone = ContactNormalizer.NormalizePhone(request.Phone);

        var passwordErrors = await _passwords.ValidateAsync(request.Password);
        if (passwordErrors.Count > 0)
        {
            throw AuthErrors.Field("password", [.. passwordErrors]);
        }

        // Tenant-filtered: only the customers of THIS shop count.
        if (await CustomerContacts.InUseAsync(_context, email, phone, cancellationToken))
        {
            throw email is not null
                ? AuthErrors.Field("email", "Un compte client existe déjà avec cette adresse e-mail. Connectez-vous.")
                : AuthErrors.Field("phone", "Un compte client existe déjà avec ce numéro de téléphone. Connectez-vous.");
        }

        var now = _timeProvider.GetUtcNow();
        var passwordHash = _passwords.Hash(request.Password);
        var code = SecureTokens.NewNumericCode();

        var registration = await _context.CustomerRegistrations.FirstOrDefaultAsync(
            r => r.CompletedAt == null && ((email != null && r.Email == email) || (phone != null && r.Phone == phone)),
            cancellationToken);

        if (registration is null)
        {
            var publicId = Guid.NewGuid();
            registration = CustomerRegistration.Start(
                publicId, request.FullName, email, phone, passwordHash,
                _codeHasher.Hash(code, CustomerSignUpCodes.Salt(publicId)), now);
            _context.CustomerRegistrations.Add(registration);
        }
        else
        {
            // Same contact again (lost code, new password): same sign-up, cooldown and limits still apply.
            registration.Restart(
                request.FullName, passwordHash, _codeHasher.Hash(code, CustomerSignUpCodes.Salt(registration.PublicId)), now);
        }

        _audit.Add(new AuditEntry(
            AuditActions.RegistrationStarted, UserId: null, ContactMasking.Mask(registration.Channel, registration.Destination),
            IpAddress: null, storeId, EntityType: nameof(CustomerRegistration), EntityId: registration.PublicId.ToString()));

        try
        {
            await _context.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            // Two simultaneous requests for the same contact in this shop: the unique index keeps only one.
            throw AuthErrors.Field("contact", "Une inscription est déjà en cours pour ce contact. Réessayez dans un instant.");
        }

        await _sender.SendSignUpCodeAsync(registration.Channel, registration.Destination, code, cancellationToken);

        return CustomerSignUpStartedDto.From(registration);
    }
}

/// <summary>
/// Customer sign-up step 2: checks the code, then creates the login account and the customer of this shop in ONE
/// transaction, and opens the session (the customer is signed in right away).
/// </summary>
public sealed record VerifyCustomerSignUpCommand(Guid RegistrationId, string Code) : IRequest<IssuedCustomerSession>;

public sealed class VerifyCustomerSignUpCommandValidator : AbstractValidator<VerifyCustomerSignUpCommand>
{
    public VerifyCustomerSignUpCommandValidator()
    {
        RuleFor(x => x.RegistrationId).NotEmpty().WithMessage("Inscription introuvable.").OverridePropertyName("registrationId");
        RuleFor(x => x.Code)
            .Matches("^[0-9]{6}$").WithMessage("Le code doit contenir 6 chiffres.")
            .OverridePropertyName("code");
    }
}

public sealed class VerifyCustomerSignUpCommandHandler : IRequestHandler<VerifyCustomerSignUpCommand, IssuedCustomerSession>
{
    private const string AlreadyCustomerMessage = "Un compte client existe déjà avec ce contact. Connectez-vous.";

    private readonly IApplicationDbContext _context;
    private readonly ITenantContext _tenant;
    private readonly IUserAccounts _accounts;
    private readonly ICodeHasher _codeHasher;
    private readonly CustomerSessionIssuer _sessions;
    private readonly TimeProvider _timeProvider;
    private readonly AuditTrail _audit;

    public VerifyCustomerSignUpCommandHandler(
        IApplicationDbContext context, ITenantContext tenant, IUserAccounts accounts, ICodeHasher codeHasher,
        CustomerSessionIssuer sessions, TimeProvider timeProvider, AuditTrail audit)
    {
        _context = context;
        _tenant = tenant;
        _accounts = accounts;
        _codeHasher = codeHasher;
        _sessions = sessions;
        _timeProvider = timeProvider;
        _audit = audit;
    }

    public async Task<IssuedCustomerSession> Handle(VerifyCustomerSignUpCommand request, CancellationToken cancellationToken)
    {
        var storeId = _tenant.RequiredStoreId;
        var now = _timeProvider.GetUtcNow();

        // Tenant-filtered: a sign-up started on another shop is not found here.
        var registration = await _context.CustomerRegistrations
            .FirstOrDefaultAsync(r => r.PublicId == request.RegistrationId && r.CompletedAt == null, cancellationToken);

        if (registration is null || registration.IsExpired(now))
        {
            throw AuthErrors.Field("registrationId", "Inscription introuvable ou expirée. Veuillez recommencer.");
        }

        var masked = ContactMasking.Mask(registration.Channel, registration.Destination);
        var result = registration.VerifyCode(
            _codeHasher.Hash(request.Code, CustomerSignUpCodes.Salt(registration.PublicId)), now);

        if (result != CodeCheckResult.Verified)
        {
            // Saves the failed attempt (the counter is what stops brute force). Never the code itself.
            _audit.Add(new AuditEntry(
                AuditActions.RegistrationVerificationFailed, UserId: null, masked, IpAddress: null, storeId,
                EntityType: nameof(CustomerRegistration), EntityId: registration.PublicId.ToString(),
                NewValues: AuditTrail.Details(new { result = result.ToString() })));
            await _context.SaveChangesAsync(cancellationToken);

            throw result switch
            {
                CodeCheckResult.WrongCode when registration.RemainingAttempts > 0 => AuthErrors.Field(
                    "code", $"Code incorrect. Il vous reste {registration.RemainingAttempts} essai(s)."),
                CodeCheckResult.Expired => AuthErrors.Field("code", "Ce code a expiré. Demandez un nouveau code."),
                _ => AuthErrors.Field("code", "Trop de tentatives. Demandez un nouveau code."),
            };
        }

        if (await CustomerContacts.InUseAsync(_context, registration.Email, registration.Phone, cancellationToken))
        {
            throw AuthErrors.Field("registrationId", AlreadyCustomerMessage);
        }

        string userId;
        try
        {
            userId = await _context.ExecuteInTransactionAsync(async () =>
            {
                var newUserId = await _accounts.CreateCustomerAccountAsync(
                    new NewCustomerAccount(
                        storeId,
                        registration.FullName,
                        registration.Email,
                        registration.Phone,
                        registration.PasswordHash,
                        EmailConfirmed: registration.Channel == VerificationChannel.Email,
                        PhoneConfirmed: registration.Channel == VerificationChannel.Sms),
                    cancellationToken);

                // StoreId is set from the current shop by the persistence layer.
                _context.Customers.Add(Customer.Create(newUserId, registration.FullName, registration.Email, registration.Phone));
                registration.Complete(now);

                // Saved in the same transaction: no audit line for a sign-up that was rolled back.
                _audit.Add(new AuditEntry(AuditActions.AccountCreated, newUserId, masked, IpAddress: null, storeId,
                    EntityType: nameof(Customer), EntityId: newUserId));

                await _context.SaveChangesAsync(cancellationToken);
                return newUserId;
            }, cancellationToken);
        }
        catch (DbUpdateException)
        {
            // A simultaneous verification created the customer first: nothing was saved (rollback).
            throw AuthErrors.Field("registrationId", AlreadyCustomerMessage);
        }

        return await _sessions.IssueAsync(userId, cancellationToken);
    }
}

/// <summary>Sends a new code for a customer sign-up (60 seconds between codes, 5 codes per sign-up).</summary>
public sealed record ResendCustomerSignUpCodeCommand(Guid RegistrationId) : IRequest<CustomerCodeResentDto>;

public sealed class ResendCustomerSignUpCodeCommandHandler : IRequestHandler<ResendCustomerSignUpCodeCommand, CustomerCodeResentDto>
{
    private readonly IApplicationDbContext _context;
    private readonly ICodeHasher _codeHasher;
    private readonly CustomerCodeSender _sender;
    private readonly TimeProvider _timeProvider;

    public ResendCustomerSignUpCodeCommandHandler(
        IApplicationDbContext context, ICodeHasher codeHasher, CustomerCodeSender sender, TimeProvider timeProvider)
    {
        _context = context;
        _codeHasher = codeHasher;
        _sender = sender;
        _timeProvider = timeProvider;
    }

    public async Task<CustomerCodeResentDto> Handle(ResendCustomerSignUpCodeCommand request, CancellationToken cancellationToken)
    {
        var now = _timeProvider.GetUtcNow();

        var registration = await _context.CustomerRegistrations
            .FirstOrDefaultAsync(r => r.PublicId == request.RegistrationId && r.CompletedAt == null, cancellationToken);

        if (registration is null || registration.IsExpired(now))
        {
            throw AuthErrors.Field("registrationId", "Inscription introuvable ou expirée. Veuillez recommencer.");
        }

        var code = SecureTokens.NewNumericCode();
        registration.ResendCode(_codeHasher.Hash(code, CustomerSignUpCodes.Salt(registration.PublicId)), now);
        await _context.SaveChangesAsync(cancellationToken);

        await _sender.SendSignUpCodeAsync(registration.Channel, registration.Destination, code, cancellationToken);

        return new CustomerCodeResentDto(registration.CodeExpiresAt!.Value, registration.ResendAvailableAt);
    }
}

internal static class CustomerContacts
{
    /// <summary>True when a customer of the CURRENT shop (tenant filter) already uses this email or phone.</summary>
    public static Task<bool> InUseAsync(IApplicationDbContext context, string? email, string? phone, CancellationToken cancellationToken) =>
        context.Customers.AnyAsync(
            c => (email != null && c.Email == email) || (phone != null && c.Phone == phone), cancellationToken);
}

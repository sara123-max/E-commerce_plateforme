using CleanArchitecture.Application.Common.Auditing;
using CleanArchitecture.Domain.Constants;
using CleanArchitecture.Domain.Entities;
using CleanArchitecture.Domain.Enums;
using CleanArchitecture.Application.Common.Interfaces;
using CleanArchitecture.Application.Common.Security;
using CleanArchitecture.Application.Features.Auth.Common;

namespace CleanArchitecture.Application.Features.Auth.Registration;

/// <summary>Sign-up step 2: checks the 6-digit code and returns the single-use ticket for step 3.</summary>
public sealed record VerifyRegistrationCommand(Guid RegistrationId, string Code) : IRequest<RegistrationVerifiedDto>;

public sealed class VerifyRegistrationCommandValidator : AbstractValidator<VerifyRegistrationCommand>
{
    public VerifyRegistrationCommandValidator()
    {
        RuleFor(x => x.RegistrationId).NotEmpty().WithMessage("Inscription introuvable.").OverridePropertyName("registrationId");
        RuleFor(x => x.Code)
            .Matches("^[0-9]{6}$").WithMessage("Le code doit contenir 6 chiffres.")
            .OverridePropertyName("code");
    }
}

public sealed class VerifyRegistrationCommandHandler : IRequestHandler<VerifyRegistrationCommand, RegistrationVerifiedDto>
{
    private readonly IApplicationDbContext _context;
    private readonly ICodeHasher _codeHasher;
    private readonly TimeProvider _timeProvider;
    private readonly AuditTrail _audit;

    public VerifyRegistrationCommandHandler(
        IApplicationDbContext context, ICodeHasher codeHasher, TimeProvider timeProvider, AuditTrail audit)
    {
        _context = context;
        _codeHasher = codeHasher;
        _timeProvider = timeProvider;
        _audit = audit;
    }

    private void Audit(PendingRegistration registration, string action, string? details = null) =>
        _audit.Add(new AuditEntry(
            action, UserId: null, ContactMasking.Mask(registration.Channel, registration.Destination), IpAddress: null,
            EntityType: nameof(PendingRegistration), EntityId: registration.PublicId.ToString(), NewValues: details));

    public async Task<RegistrationVerifiedDto> Handle(VerifyRegistrationCommand request, CancellationToken cancellationToken)
    {
        var now = _timeProvider.GetUtcNow();

        var registration = await _context.PendingRegistrations
            .FirstOrDefaultAsync(r => r.PublicId == request.RegistrationId && r.CompletedAt == null, cancellationToken);

        if (registration is null || registration.IsExpired(now))
        {
            throw AuthErrors.Field("registrationId", "Inscription introuvable ou expirée. Veuillez recommencer.");
        }

        var result = registration.VerifyCode(
            _codeHasher.Hash(request.Code, RegistrationCodes.Salt(registration.PublicId)), now);

        if (result == CodeCheckResult.Verified)
        {
            var ticket = SecureTokens.NewToken();
            registration.IssueTicket(SecureTokens.Hash(ticket), now);
            Audit(registration, AuditActions.RegistrationVerified);
            await _context.SaveChangesAsync(cancellationToken);

            return new RegistrationVerifiedDto(ticket, registration.TicketExpiresAt!.Value);
        }

        // Saves the failed attempt (the attempt counter is what stops brute force). Never the code itself.
        Audit(registration, AuditActions.RegistrationVerificationFailed, AuditTrail.Details(new { result = result.ToString() }));
        await _context.SaveChangesAsync(cancellationToken);

        throw result switch
        {
            CodeCheckResult.WrongCode when registration.RemainingAttempts > 0 => AuthErrors.Field(
                "code", $"Code incorrect. Il vous reste {registration.RemainingAttempts} essai(s)."),
            CodeCheckResult.WrongCode or CodeCheckResult.TooManyAttempts => AuthErrors.Field(
                "code", "Trop de tentatives. Demandez un nouveau code."),
            CodeCheckResult.Expired => AuthErrors.Field("code", "Ce code a expiré. Demandez un nouveau code."),
            _ => AuthErrors.Field("code", "Ce code a déjà été utilisé."),
        };
    }
}

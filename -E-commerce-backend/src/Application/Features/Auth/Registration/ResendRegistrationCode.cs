using CleanArchitecture.Application.Common.Interfaces;
using CleanArchitecture.Application.Common.Security;
using CleanArchitecture.Application.Features.Auth.Common;

namespace CleanArchitecture.Application.Features.Auth.Registration;

/// <summary>Sends a new code (60 s cooldown, 5 codes max per sign-up). The previous code stops working.</summary>
public sealed record ResendRegistrationCodeCommand(Guid RegistrationId) : IRequest<CodeResentDto>;

public sealed class ResendRegistrationCodeCommandHandler : IRequestHandler<ResendRegistrationCodeCommand, CodeResentDto>
{
    private readonly IApplicationDbContext _context;
    private readonly ICodeHasher _codeHasher;
    private readonly VerificationCodeSender _sender;
    private readonly TimeProvider _timeProvider;

    public ResendRegistrationCodeCommandHandler(
        IApplicationDbContext context, ICodeHasher codeHasher, VerificationCodeSender sender, TimeProvider timeProvider)
    {
        _context = context;
        _codeHasher = codeHasher;
        _sender = sender;
        _timeProvider = timeProvider;
    }

    public async Task<CodeResentDto> Handle(ResendRegistrationCodeCommand request, CancellationToken cancellationToken)
    {
        var now = _timeProvider.GetUtcNow();

        var registration = await _context.PendingRegistrations
            .FirstOrDefaultAsync(r => r.PublicId == request.RegistrationId && r.CompletedAt == null, cancellationToken);

        if (registration is null || registration.IsExpired(now))
        {
            throw AuthErrors.Field("registrationId", "Inscription introuvable ou expirée. Veuillez recommencer.");
        }

        var code = SecureTokens.NewNumericCode();
        registration.ResendCode(_codeHasher.Hash(code, RegistrationCodes.Salt(registration.PublicId)), now);
        await _context.SaveChangesAsync(cancellationToken);

        await _sender.SendAsync(registration.Channel, registration.Destination, code, VerificationPurpose.Registration, cancellationToken);

        return new CodeResentDto(registration.CodeExpiresAt!.Value, registration.ResendAvailableAt);
    }
}

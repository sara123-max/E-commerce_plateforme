using CleanArchitecture.Domain.Entities;
using CleanArchitecture.Domain.Enums;
using CleanArchitecture.Application.Features.Auth.Common;

namespace CleanArchitecture.Application.Features.Auth.Registration;

/// <summary>Answer of step 1: where the code was sent and when a new one can be requested.</summary>
public sealed record RegistrationStartedDto(
    Guid RegistrationId,
    VerificationChannel Channel,
    string MaskedDestination,
    DateTimeOffset CodeExpiresAt,
    DateTimeOffset ResendAvailableAt)
{
    internal static RegistrationStartedDto From(PendingRegistration registration) => new(
        registration.PublicId,
        registration.Channel,
        ContactMasking.Mask(registration.Channel, registration.Destination),
        registration.CodeExpiresAt!.Value,
        registration.ResendAvailableAt);
}

/// <summary>Answer of step 2: the single-use ticket that authorises step 3 (shop information).</summary>
public sealed record RegistrationVerifiedDto(string RegistrationTicket, DateTimeOffset TicketExpiresAt);

public sealed record CodeResentDto(DateTimeOffset CodeExpiresAt, DateTimeOffset ResendAvailableAt);

internal static class RegistrationCodes
{
    /// <summary>Salt of the code hash: ties a code to ONE sign-up.</summary>
    public static string Salt(Guid registrationId) => "registration:" + registrationId.ToString("N");
}

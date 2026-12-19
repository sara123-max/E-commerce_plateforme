using CleanArchitecture.Application.Common.Interfaces;
using CleanArchitecture.Application.Features.Auth.Common;
using CleanArchitecture.Domain.Entities;
using CleanArchitecture.Domain.Enums;

namespace CleanArchitecture.Application.Features.CustomerAccount;

/// <summary>What the customer sees of their own account (never the merchant's internal notes).</summary>
public sealed record CustomerProfileDto(string FullName, string? Email, string? Phone)
{
    internal static CustomerProfileDto From(Customer customer) => new(customer.FullName, customer.Email, customer.Phone);
}

/// <summary>Body returned by the customer login / refresh / sign-up verification. The refresh token travels in an HttpOnly cookie.</summary>
public sealed record CustomerSessionDto(string AccessToken, DateTimeOffset AccessTokenExpiresAt, CustomerProfileDto Customer);

public sealed record IssuedCustomerSession(CustomerSessionDto Session, IssuedRefreshToken RefreshToken);

/// <summary>Answer of the sign-up step 1: where the code was sent and when a new one can be requested.</summary>
public sealed record CustomerSignUpStartedDto(
    Guid RegistrationId,
    VerificationChannel Channel,
    string MaskedDestination,
    DateTimeOffset CodeExpiresAt,
    DateTimeOffset ResendAvailableAt)
{
    internal static CustomerSignUpStartedDto From(CustomerRegistration registration) => new(
        registration.PublicId,
        registration.Channel,
        ContactMasking.Mask(registration.Channel, registration.Destination),
        registration.CodeExpiresAt!.Value,
        registration.ResendAvailableAt);
}

public sealed record CustomerCodeResentDto(DateTimeOffset CodeExpiresAt, DateTimeOffset ResendAvailableAt);

internal static class CustomerSignUpCodes
{
    /// <summary>Salt of the code hash: ties a code to ONE customer sign-up.</summary>
    public static string Salt(Guid registrationId) => "customer-registration:" + registrationId.ToString("N");
}

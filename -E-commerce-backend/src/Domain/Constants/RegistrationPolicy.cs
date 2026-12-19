namespace CleanArchitecture.Domain.Constants;

/// <summary>Security limits of merchant sign-up (Phase 2, decision D18).</summary>
public static class RegistrationPolicy
{
    /// <summary>A verification code is valid for 10 minutes.</summary>
    public static readonly TimeSpan CodeLifetime = TimeSpan.FromMinutes(10);

    /// <summary>Wrong codes allowed before the code is invalidated (a new one must be requested).</summary>
    public const int MaxCodeAttempts = 5;

    /// <summary>Minimum delay between two codes sent for the same sign-up.</summary>
    public static readonly TimeSpan ResendCooldown = TimeSpan.FromSeconds(60);

    /// <summary>Maximum codes sent during one sign-up window (protects the email/SMS budget and the user).</summary>
    public const int MaxCodesSent = 5;

    /// <summary>After verification, step 3 (shop information) must be completed within 30 minutes.</summary>
    public static readonly TimeSpan TicketLifetime = TimeSpan.FromMinutes(30);

    /// <summary>An unfinished sign-up is abandoned after 24 hours.</summary>
    public static readonly TimeSpan RegistrationLifetime = TimeSpan.FromHours(24);
}

namespace CleanArchitecture.Domain.Constants;

/// <summary>Security limits of password recovery (decision D17).</summary>
public static class PasswordResetPolicy
{
    /// <summary>Email reset links (ASP.NET Identity tokens) are valid for 1 hour.</summary>
    public static readonly TimeSpan LinkLifetime = TimeSpan.FromHours(1);

    /// <summary>SMS reset codes (phone-only accounts) are valid for 10 minutes.</summary>
    public static readonly TimeSpan CodeLifetime = TimeSpan.FromMinutes(10);

    public const int MaxCodeAttempts = 5;

    /// <summary>Minimum delay between two SMS codes for the same account.</summary>
    public static readonly TimeSpan ResendCooldown = TimeSpan.FromSeconds(60);
}

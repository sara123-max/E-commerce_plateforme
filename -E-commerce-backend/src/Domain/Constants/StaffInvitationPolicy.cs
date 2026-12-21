namespace CleanArchitecture.Domain.Constants;

/// <summary>Security limits of staff invitations (US-010, decisions D52–D53).</summary>
public static class StaffInvitationPolicy
{
    /// <summary>An invitation link is valid for 7 days.</summary>
    public static readonly TimeSpan Lifetime = TimeSpan.FromDays(7);

    /// <summary>Minimum delay between two sends of the same invitation.</summary>
    public static readonly TimeSpan ResendCooldown = TimeSpan.FromMinutes(1);

    /// <summary>Maximum sends of one invitation (first send included): protects the email/SMS budget and the person.</summary>
    public const int MaxSends = 5;
}

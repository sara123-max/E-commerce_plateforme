namespace CleanArchitecture.Web.Infrastructure;

public static class RateLimitingPolicies
{
    /// <summary>Public authentication endpoints: limited per IP address (RateLimiting:AuthPermitLimit per minute).</summary>
    public const string Auth = "auth";
}

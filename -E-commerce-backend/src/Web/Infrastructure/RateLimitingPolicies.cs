namespace CleanArchitecture.Web.Infrastructure;

public static class RateLimitingPolicies
{
    /// <summary>Public authentication endpoints: limited per IP address (RateLimiting:AuthPermitLimit per minute).</summary>
    public const string Auth = "auth";

    /// <summary>Storefront page views (D51): limited per IP address (RateLimiting:VisitPermitLimit per minute).</summary>
    public const string Visits = "visits";
}

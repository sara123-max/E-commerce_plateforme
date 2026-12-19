namespace CleanArchitecture.Web.Infrastructure;

/// <summary>
/// Names of the CORS policies registered in <c>AddWebServices</c>.
/// </summary>
public static class CorsPolicies
{
    /// <summary>
    /// Allows the React frontend origins listed in configuration under <c>Cors:AllowedOrigins</c>.
    /// Wildcard subdomains such as <c>http://*.localhost:5173</c> are supported for shop storefronts.
    /// </summary>
    public const string Frontend = "Frontend";
}

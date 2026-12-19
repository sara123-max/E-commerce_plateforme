namespace CleanArchitecture.Infrastructure.Tenancy;

/// <summary>Configuration section "Tenancy".</summary>
public sealed class TenancyOptions
{
    public const string SectionName = "Tenancy";

    /// <summary>
    /// Domains under which shops live as subdomains: "localhost" in development
    /// (fashion.localhost), the production domain later (fashion.tunishop.com).
    /// Empty = storefront resolution by host is disabled.
    /// </summary>
    public string[] RootDomains { get; set; } = [];
}

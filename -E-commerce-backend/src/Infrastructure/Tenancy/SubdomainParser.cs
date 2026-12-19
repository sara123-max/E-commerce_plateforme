using CleanArchitecture.Domain.Entities;
using CleanArchitecture.Domain.Exceptions;

namespace CleanArchitecture.Infrastructure.Tenancy;

public static class SubdomainParser
{
    /// <summary>
    /// Returns the shop subdomain of a request host ("fashion.localhost" -> "fashion"),
    /// or null when the host is the platform itself, a reserved name (www, api, admin...),
    /// a deeper name (a.b.localhost) or a foreign domain.
    /// </summary>
    public static string? GetShopSubdomain(string? host, IEnumerable<string> rootDomains)
    {
        if (string.IsNullOrWhiteSpace(host))
        {
            return null;
        }

        var normalizedHost = host.Trim().TrimEnd('.').ToLowerInvariant();

        foreach (var rootDomain in rootDomains)
        {
            var root = rootDomain.Trim().Trim('.').ToLowerInvariant();
            if (root.Length == 0)
            {
                continue;
            }

            var suffix = "." + root;
            if (!normalizedHost.EndsWith(suffix, StringComparison.Ordinal))
            {
                continue;
            }

            var label = normalizedHost[..^suffix.Length];
            if (label.Length == 0 || label.Contains('.'))
            {
                return null;
            }

            try
            {
                return Store.NormalizeSubdomain(label);
            }
            catch (DomainException)
            {
                return null; // invalid or reserved: not a shop
            }
        }

        return null;
    }
}

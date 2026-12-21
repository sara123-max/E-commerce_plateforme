using System.Text.RegularExpressions;
using CleanArchitecture.Domain.Exceptions;

namespace CleanArchitecture.Domain.Entities;

/// <summary>
/// A merchant's shop. One shop = one tenant (decision D1): every tenant-owned row carries its Id as StoreId.
/// Store itself is platform-level and is NOT tenant-filtered.
/// </summary>
public partial class Store : BaseAuditableEntity
{
    public const int SubdomainMinLength = 3;
    public const int SubdomainMaxLength = 63;

    /// <summary>Subdomains that can never be used by a shop.</summary>
    public static readonly IReadOnlySet<string> ReservedSubdomains = new HashSet<string>(StringComparer.Ordinal)
    {
        "www", "api", "app", "admin", "superadmin", "dashboard", "mail", "smtp",
        "static", "cdn", "assets", "help", "support", "status", "tunishop"
    };

    // Required by EF Core.
    private Store()
    {
    }

    /// <summary>Creates a shop after validating its name and subdomain.</summary>
    public static Store Create(string name, string subdomain)
    {
        var store = new Store { Subdomain = NormalizeSubdomain(subdomain) };
        store.Rename(name);
        return store;
    }

    public string Name { get; private set; } = string.Empty;

    /// <summary>Lower-case, unique across the platform (e.g. "fashion" for fashion.tunishop.com).</summary>
    public string Subdomain { get; private set; } = string.Empty;

    public string? LogoUrl { get; set; }
    public string? FaviconUrl { get; set; }
    public string? Description { get; set; }
    public string? Address { get; set; }
    public string? Phone { get; set; }
    public string? Email { get; set; }

    /// <summary>ISO 4217 code. TND by default (amounts have 3 decimals, decision D14).</summary>
    public string Currency { get; set; } = "TND";
    public string Language { get; set; } = "fr";
    public string TimeZone { get; set; } = "Africa/Tunis";

    public const int SuspensionReasonMaxLength = 500;

    /// <summary>
    /// Only Active shops serve their storefront and let their team work (D25, D40). Changed by the Super Admin through
    /// <see cref="Suspend"/> / <see cref="Reactivate"/>; independent from the subscription's status (D45).
    /// </summary>
    public StoreStatus Status { get; private set; } = StoreStatus.Active;

    /// <summary>Current suspension (null when the shop is not suspended). The full history is in the audit log.</summary>
    public DateTimeOffset? SuspendedAt { get; private set; }
    public string? SuspendedByUserId { get; private set; }
    public string? SuspensionReason { get; private set; }

    /// <summary>
    /// The merchant shows the automatic home page (D23) instead of the page they built (D55). Their own page is kept,
    /// and publishing it again switches this off.
    /// </summary>
    public bool UsesAutomaticHomepage { get; private set; }

    public void UseAutomaticHomepage(bool automatic) => UsesAutomaticHomepage = automatic;

    public ICollection<Subscription> Subscriptions { get; private set; } = new List<Subscription>();

    public void Rename(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            throw new DomainException("Le nom de la boutique est obligatoire.");
        }

        Name = name.Trim();
    }

    /// <summary>The Super Admin suspends the shop (US-060): storefront and team blocked, data kept (D40).</summary>
    public void Suspend(string reason, string superAdminUserId, DateTimeOffset now)
    {
        if (Status != StoreStatus.Active)
        {
            throw new DomainException("Seule une boutique active peut être suspendue.");
        }

        var trimmed = (reason ?? string.Empty).Trim();
        if (trimmed.Length == 0 || trimmed.Length > SuspensionReasonMaxLength)
        {
            throw new DomainException($"Le motif de la suspension est obligatoire ({SuspensionReasonMaxLength} caractères au plus).");
        }

        if (string.IsNullOrWhiteSpace(superAdminUserId))
        {
            throw new DomainException("L'administrateur qui suspend la boutique est obligatoire.");
        }

        Status = StoreStatus.Suspended;
        SuspendedAt = now;
        SuspendedByUserId = superAdminUserId;
        SuspensionReason = trimmed;
    }

    /// <summary>
    /// The Super Admin reactivates a suspended shop. Its storefront opens again only if its subscription also allows it
    /// (D25, D39).
    /// </summary>
    public void Reactivate()
    {
        if (Status != StoreStatus.Suspended)
        {
            throw new DomainException("Seule une boutique suspendue peut être réactivée.");
        }

        Status = StoreStatus.Active;
        SuspendedAt = null;
        SuspendedByUserId = null;
        SuspensionReason = null;
    }

    /// <summary>
    /// Validates and normalises a subdomain: 3-63 characters, lower-case letters, digits and hyphens,
    /// no hyphen at the start or end, not reserved.
    /// </summary>
    public static string NormalizeSubdomain(string subdomain)
    {
        var value = (subdomain ?? string.Empty).Trim().ToLowerInvariant();

        if (value.Length < SubdomainMinLength || value.Length > SubdomainMaxLength || !SubdomainPattern().IsMatch(value))
        {
            throw new DomainException(
                "Le sous-domaine doit contenir 3 à 63 caractères : lettres minuscules, chiffres et tirets (pas de tiret au début ni à la fin).");
        }

        if (ReservedSubdomains.Contains(value))
        {
            throw new DomainException($"Le sous-domaine « {value} » est réservé.");
        }

        return value;
    }

    [GeneratedRegex("^[a-z0-9](?:[a-z0-9-]*[a-z0-9])?$")]
    private static partial Regex SubdomainPattern();
}

using CleanArchitecture.Domain.Constants;
using CleanArchitecture.Domain.Exceptions;

namespace CleanArchitecture.Domain.Entities;

/// <summary>
/// A delivery option of a shop (US-073, D23): e.g. "Livraison à domicile — 8 TND — 2 à 4 jours — Grand Tunis".
/// The customer chooses one at checkout, among the active methods that deliver to the governorate of their address.
/// The order keeps a copy of its name, delay and fee, so editing or deleting it never changes an existing order.
/// </summary>
public class DeliveryMethod : BaseTenantEntity
{
    public const int NameMaxLength = 100;
    public const int DescriptionMaxLength = 300;
    public const int CarrierMaxLength = 100;
    /// <summary>Length of the delay text copied into an order ("2 à 4 jours").</summary>
    public const int EstimatedDelayMaxLength = 50;
    public const int DaysLimit = 60;
    public const decimal MaxAmount = 1_000_000m;
    /// <summary>Delivery methods a shop can have.</summary>
    public const int MaxPerStore = 20;

    // Required by EF Core.
    private DeliveryMethod()
    {
    }

    public string Name { get; private set; } = string.Empty;
    public string? Description { get; private set; }
    public DeliveryType Type { get; private set; } = DeliveryType.HomeDelivery;

    /// <summary>Who delivers: the shop itself, INTIGO, Aramex, Navex… Information only (no carrier integration).</summary>
    public string Carrier { get; private set; } = string.Empty;

    /// <summary>Delivery fee added to the order (TND, 3 decimals). 0 = always free.</summary>
    public decimal Fee { get; private set; }

    /// <summary>Order subtotal from which delivery is free (TND). Null = never free (unless Fee is 0).</summary>
    public decimal? FreeShippingThreshold { get; private set; }

    /// <summary>Governorates this method delivers to (official spellings, see <see cref="TunisianGovernorates"/>). Never empty.</summary>
    public string[] Governorates { get; private set; } = [];

    /// <summary>Delivery time in days, both set or both empty (0 = the same day).</summary>
    public int? MinDays { get; private set; }

    public int? MaxDays { get; private set; }

    public bool IsActive { get; private set; } = true;

    /// <summary>Display order on the storefront (smallest first).</summary>
    public int SortOrder { get; private set; }

    public static DeliveryMethod Create(DeliveryMethodDetails details)
    {
        var method = new DeliveryMethod();
        method.Update(details);
        return method;
    }

    public void Update(DeliveryMethodDetails details)
    {
        ArgumentNullException.ThrowIfNull(details);

        if (string.IsNullOrWhiteSpace(details.Name))
        {
            throw new DomainException("Le nom du mode de livraison est obligatoire.");
        }

        if (string.IsNullOrWhiteSpace(details.Carrier))
        {
            throw new DomainException("Indiquez qui assure la livraison.");
        }

        if (details.Fee < 0 || details.Fee > MaxAmount)
        {
            throw new DomainException("Les frais de livraison doivent être compris entre 0 et 1 000 000 DT.");
        }

        if (details.FreeShippingThreshold is { } threshold && (threshold <= 0 || threshold > MaxAmount))
        {
            throw new DomainException("Le montant de la livraison gratuite doit être supérieur à 0.");
        }

        if (details.MinDays.HasValue != details.MaxDays.HasValue)
        {
            throw new DomainException("Indiquez le délai minimum et le délai maximum, ou aucun des deux.");
        }

        if (details.MinDays is { } min && details.MaxDays is { } max &&
            (min < 0 || max > DaysLimit || min > max))
        {
            throw new DomainException($"Le délai doit aller de 0 à {DaysLimit} jours, le minimum ne dépassant pas le maximum.");
        }

        Name = Limit(details.Name.Trim(), NameMaxLength, "Le nom");
        Description = string.IsNullOrWhiteSpace(details.Description)
            ? null
            : Limit(details.Description.Trim(), DescriptionMaxLength, "La description");
        Type = details.Type;
        Carrier = Limit(details.Carrier.Trim(), CarrierMaxLength, "Le transporteur");
        Fee = details.Fee;
        FreeShippingThreshold = details.FreeShippingThreshold;
        Governorates = NormalizeGovernorates(details.Governorates);
        MinDays = details.MinDays;
        MaxDays = details.MaxDays;
        IsActive = details.IsActive;
        SortOrder = details.SortOrder;
    }

    /// <summary>True when this method delivers to <paramref name="governorate"/> (case ignored).</summary>
    public bool Serves(string governorate) =>
        Governorates.Any(g => string.Equals(g, governorate.Trim(), StringComparison.OrdinalIgnoreCase));

    /// <summary>The fee for an order of <paramref name="subtotal"/>: free from the threshold up.</summary>
    public decimal FeeFor(decimal subtotal) =>
        FreeShippingThreshold is { } threshold && subtotal >= threshold ? 0m : Fee;

    /// <summary>What the customer reads: "2 à 4 jours", "24 h"… Null when no delay is set.</summary>
    public string? EstimatedDelay => DelayText(MinDays, MaxDays);

    public static string? DelayText(int? minDays, int? maxDays)
    {
        if (minDays is not { } min || maxDays is not { } max)
        {
            return null;
        }

        if (max == 0)
        {
            return "Le jour même";
        }

        var unit = max > 1 ? "jours" : "jour";
        return min == max ? $"{max} {unit}" : $"{min} à {max} {unit}";
    }

    private static string[] NormalizeGovernorates(IEnumerable<string> values)
    {
        var chosen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var value in values)
        {
            chosen.Add(TunisianGovernorates.Find(value)
                       ?? throw new DomainException($"« {value} » n'est pas un gouvernorat."));
        }

        if (chosen.Count == 0)
        {
            throw new DomainException("Choisissez au moins un gouvernorat de livraison.");
        }

        // Stored in the official order, so the list always reads the same way.
        return [.. TunisianGovernorates.All.Where(chosen.Contains)];
    }

    private static string Limit(string value, int max, string label) =>
        value.Length > max ? throw new DomainException($"{label} est trop long ({max} caractères maximum).") : value;
}

/// <summary>Everything the merchant sets on a delivery method (create and update take the same values).</summary>
public sealed record DeliveryMethodDetails(
    string Name,
    string? Description,
    DeliveryType Type,
    string Carrier,
    decimal Fee,
    decimal? FreeShippingThreshold,
    IReadOnlyCollection<string> Governorates,
    int? MinDays,
    int? MaxDays,
    bool IsActive,
    int SortOrder);

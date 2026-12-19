namespace CleanArchitecture.Domain.Constants;

/// <summary>The 24 governorates of Tunisia: the only values accepted in a delivery address (the storefront shows a list).</summary>
public static class TunisianGovernorates
{
    public static readonly IReadOnlyList<string> All =
    [
        "Ariana", "Béja", "Ben Arous", "Bizerte", "Gabès", "Gafsa", "Jendouba", "Kairouan",
        "Kasserine", "Kébili", "Le Kef", "Mahdia", "La Manouba", "Médenine", "Monastir", "Nabeul",
        "Sfax", "Sidi Bouzid", "Siliana", "Sousse", "Tataouine", "Tozeur", "Tunis", "Zaghouan",
    ];

    /// <summary>The official spelling of <paramref name="value"/> (case ignored), or null when it is not a governorate.</summary>
    public static string? Find(string? value) =>
        string.IsNullOrWhiteSpace(value)
            ? null
            : All.FirstOrDefault(g => string.Equals(g, value.Trim(), StringComparison.OrdinalIgnoreCase));
}

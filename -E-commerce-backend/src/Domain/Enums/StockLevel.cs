namespace CleanArchitecture.Domain.Enums;

/// <summary>Stock alert level of a product or variant (US-017). Computed, never stored.</summary>
public enum StockLevel
{
    InStock = 1,
    /// <summary>At or below the product's alert threshold ("stock faible").</summary>
    Low = 2,
    /// <summary>Nothing left ("rupture").</summary>
    OutOfStock = 3
}

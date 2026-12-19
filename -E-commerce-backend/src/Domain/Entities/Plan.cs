using CleanArchitecture.Domain.Exceptions;

namespace CleanArchitecture.Domain.Entities;

/// <summary>
/// A SaaS subscription plan (Starter, Business, Enterprise — D7). Platform-level, not tenant-owned.
/// Null limits mean "unlimited" (never a big number). A plan is never deleted: it is deactivated, and the
/// subscriptions already taken keep their own copy of its name, price and limits (D42).
/// </summary>
public class Plan : BaseAuditableEntity
{
    public const int NameMinLength = 2;
    public const int NameMaxLength = 50;

    /// <summary>Highest accepted price (TND), only to refuse typing mistakes.</summary>
    public const decimal MaxPrice = 1_000_000m;

    /// <summary>Highest finite limit; above it, use "unlimited" (null).</summary>
    public const int MaxLimit = 1_000_000;

    // Required by EF Core.
    private Plan()
    {
    }

    public static Plan Create(string name, decimal monthlyPrice, decimal yearlyPrice, int? maxProducts, int? maxUsers, int sortOrder)
    {
        var plan = new Plan();
        plan.Update(name, monthlyPrice, yearlyPrice, maxProducts, maxUsers, sortOrder);
        return plan;
    }

    public string Name { get; private set; } = string.Empty;
    public decimal MonthlyPrice { get; private set; }
    public decimal YearlyPrice { get; private set; }
    public int? MaxProducts { get; private set; }
    public int? MaxUsers { get; private set; }
    public bool IsActive { get; private set; } = true;
    public int SortOrder { get; private set; }

    public decimal PriceFor(BillingPeriod period) => period == BillingPeriod.Yearly ? YearlyPrice : MonthlyPrice;

    /// <summary>Changes the plan for FUTURE requests only (subscriptions keep their copy, D42).</summary>
    public void Update(string name, decimal monthlyPrice, decimal yearlyPrice, int? maxProducts, int? maxUsers, int sortOrder)
    {
        var trimmed = (name ?? string.Empty).Trim();
        if (trimmed.Length is < NameMinLength or > NameMaxLength)
        {
            throw new DomainException($"Le nom du plan doit contenir {NameMinLength} à {NameMaxLength} caractères.");
        }

        if (sortOrder is < 0 or > 1000)
        {
            throw new DomainException("L'ordre d'affichage doit être compris entre 0 et 1000.");
        }

        Name = trimmed;
        SetPrices(monthlyPrice, yearlyPrice);
        SetLimits(maxProducts, maxUsers);
        SortOrder = sortOrder;
    }

    public void SetPrices(decimal monthlyPrice, decimal yearlyPrice)
    {
        if (!IsValidPrice(monthlyPrice) || !IsValidPrice(yearlyPrice))
        {
            throw new DomainException(
                "Les prix d'un plan doivent être supérieurs à 0, avec 3 décimales au plus (et au plus 1 000 000 DT).");
        }

        MonthlyPrice = monthlyPrice;
        YearlyPrice = yearlyPrice;
    }

    /// <param name="maxProducts">Null = unlimited.</param>
    /// <param name="maxUsers">Null = unlimited. At least 1: the Owner counts (D37).</param>
    public void SetLimits(int? maxProducts, int? maxUsers)
    {
        if (maxProducts is <= 0 or > MaxLimit || maxUsers is <= 0 or > MaxLimit)
        {
            throw new DomainException("Les limites d'un plan doivent être comprises entre 1 et 1 000 000 (vide = illimité).");
        }

        MaxProducts = maxProducts;
        MaxUsers = maxUsers;
    }

    /// <summary>A deactivated plan can no longer be chosen; running subscriptions on it continue (D42).</summary>
    public void SetActive(bool isActive) => IsActive = isActive;

    private static bool IsValidPrice(decimal price) =>
        price > 0 && price <= MaxPrice && decimal.Round(price, 3) == price;
}

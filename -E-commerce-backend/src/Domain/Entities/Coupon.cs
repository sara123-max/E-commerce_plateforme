using CleanArchitecture.Domain.Exceptions;

namespace CleanArchitecture.Domain.Entities;

/// <summary>
/// A promo code of a shop (spec Module 10, US-038/039, D34). Percentage or fixed amount, applied to the cart's
/// subtotal; valid between two days of the shop (both included, optional) and up to a number of uses (optional).
/// The code is unique per shop and stored in capitals ("ETE2026"); customers can type it in any case.
/// A use is counted when an order is placed with it, and is not given back if that order is cancelled later.
/// </summary>
public class Coupon : BaseTenantEntity
{
    public const int CodeMinLength = 3;
    public const int CodeMaxLength = 30;
    public const decimal MaxAmount = 1_000_000m;
    public const int MaxUsesLimit = 1_000_000;

    // Required by EF Core.
    private Coupon()
    {
    }

    public string Code { get; private set; } = string.Empty;
    public CouponType Type { get; private set; }

    /// <summary>Percentage (1–100) or amount in TND (3 decimals at most).</summary>
    public decimal Value { get; private set; }

    /// <summary>First day it can be used (shop's time zone); none = right away.</summary>
    public DateOnly? StartsOn { get; private set; }

    /// <summary>Last day it can be used (shop's time zone); none = no end.</summary>
    public DateOnly? EndsOn { get; private set; }

    /// <summary>Number of orders that can use it; none = unlimited.</summary>
    public int? MaxUses { get; private set; }

    public int UsedCount { get; private set; }
    public bool IsActive { get; private set; } = true;

    public static Coupon Create(CouponDetails details)
    {
        var coupon = new Coupon();
        coupon.Apply(details);
        return coupon;
    }

    public void Update(CouponDetails details) => Apply(details);

    /// <summary>"Ete 2026 " → "ETE2026"-style: trimmed, capitals, no inner spaces.</summary>
    public static string NormalizeCode(string code) =>
        string.Concat((code ?? string.Empty).Where(c => !char.IsWhiteSpace(c))).ToUpperInvariant();

    /// <summary>Why the coupon cannot be used today (shop's day), or null when it can.</summary>
    public string? WhyNotUsable(DateOnly today)
    {
        if (!IsActive)
        {
            return "Ce code promo n'est plus valable.";
        }

        if (StartsOn is { } start && today < start)
        {
            return $"Ce code promo sera valable à partir du {start:dd/MM/yyyy}.";
        }

        if (EndsOn is { } end && today > end)
        {
            return "Ce code promo a expiré.";
        }

        if (MaxUses is { } max && UsedCount >= max)
        {
            return "Ce code promo a atteint son nombre maximal d'utilisations.";
        }

        return null;
    }

    /// <summary>The discount on a subtotal: never negative, never more than the subtotal, rounded to the millime.</summary>
    public decimal DiscountFor(decimal subtotal)
    {
        if (subtotal <= 0)
        {
            return 0m;
        }

        var discount = Type == CouponType.Percentage
            ? decimal.Round(subtotal * Value / 100m, 3, MidpointRounding.AwayFromZero)
            : Value;
        return Math.Min(discount, subtotal);
    }

    /// <summary>Counts one more order using the coupon (the caller has checked <see cref="WhyNotUsable"/>).</summary>
    public void RecordUse(DateOnly today)
    {
        if (WhyNotUsable(today) is { } reason)
        {
            throw new DomainException(reason);
        }

        UsedCount++;
    }

    private void Apply(CouponDetails d)
    {
        var code = NormalizeCode(d.Code);
        if (code.Length < CodeMinLength || code.Length > CodeMaxLength || !code.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_'))
        {
            throw new DomainException(
                $"Le code doit faire {CodeMinLength} à {CodeMaxLength} caractères : lettres, chiffres, - ou _.");
        }

        if (!Enum.IsDefined(d.Type))
        {
            throw new DomainException("Choisissez un type de réduction.");
        }

        if (d.Type == CouponType.Percentage && (d.Value <= 0 || d.Value > 100 || decimal.Round(d.Value, 2) != d.Value))
        {
            throw new DomainException("Le pourcentage doit être compris entre 0 et 100 (2 décimales au plus).");
        }

        if (d.Type == CouponType.FixedAmount && (d.Value <= 0 || d.Value > MaxAmount || decimal.Round(d.Value, 3) != d.Value))
        {
            throw new DomainException("Le montant doit être supérieur à 0 (3 décimales au plus).");
        }

        if (d.StartsOn is { } start && d.EndsOn is { } end && end < start)
        {
            throw new DomainException("La date de fin doit être après la date de début.");
        }

        if (d.MaxUses is { } max && (max < 1 || max > MaxUsesLimit))
        {
            throw new DomainException("Le nombre d'utilisations doit être d'au moins 1 (laissez vide pour illimité).");
        }

        if (d.MaxUses is { } limit && limit < UsedCount)
        {
            throw new DomainException($"Ce coupon a déjà été utilisé {UsedCount} fois : le maximum ne peut pas être plus bas.");
        }

        Code = code;
        Type = d.Type;
        Value = d.Value;
        StartsOn = d.StartsOn;
        EndsOn = d.EndsOn;
        MaxUses = d.MaxUses;
        IsActive = d.IsActive;
    }
}

public sealed record CouponDetails(
    string Code, CouponType Type, decimal Value, DateOnly? StartsOn, DateOnly? EndsOn, int? MaxUses, bool IsActive);

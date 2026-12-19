using CleanArchitecture.Application.Common.Exceptions;
using CleanArchitecture.Application.Common.Interfaces;
using CleanArchitecture.Application.Common.Models;
using CleanArchitecture.Application.Features.CustomerAccount;
using CleanArchitecture.Application.Features.Orders;
using CleanArchitecture.Application.Features.ShoppingCart;
using CleanArchitecture.Domain.Entities;
using CleanArchitecture.Domain.Enums;
using CleanArchitecture.Domain.Exceptions;

namespace CleanArchitecture.Application.Features.Coupons;

// Promo codes (spec Module 10, US-038/039, D34). Merchant side: coupons.manage (Owner, Administrateur).
// Storefront side: the customer checks a code on the checkout page; the order applies it again on the server.
// Every query goes through the tenant filter: a code of another shop does not exist here.

/// <summary>Where a coupon stands today (shop's day): what the merchant sees in the list.</summary>
public enum CouponState
{
    Active = 1,
    /// <summary>Its first day has not come yet.</summary>
    Scheduled = 2,
    /// <summary>Its last day is over.</summary>
    Expired = 3,
    /// <summary>All its uses were taken.</summary>
    UsedUp = 4,
    /// <summary>Switched off by the merchant.</summary>
    Inactive = 5,
}

public sealed record CouponDto(
    int Id,
    string Code,
    CouponType Type,
    decimal Value,
    DateOnly? StartsOn,
    DateOnly? EndsOn,
    int? MaxUses,
    int UsedCount,
    bool IsActive,
    CouponState State)
{
    internal static CouponDto From(Coupon c, DateOnly today) =>
        new(c.Id, c.Code, c.Type, c.Value, c.StartsOn, c.EndsOn, c.MaxUses, c.UsedCount, c.IsActive, CouponRules.StateOf(c, today));
}

/// <summary>What a valid code gives on the customer's current cart (the order computes it again).</summary>
public sealed record CouponPreviewDto(string Code, CouponType Type, decimal Value, decimal Subtotal, decimal Discount);

internal static class CouponRules
{
    public static ResourceNotFoundException NotFound() => new("Ce coupon est introuvable.");

    public const string UnknownCode = "Ce code promo n'existe pas.";

    /// <summary>Today in the shop's time zone (coupon days are shop days).</summary>
    public static async Task<DateOnly> ShopTodayAsync(
        IApplicationDbContext context, int storeId, TimeProvider time, CancellationToken cancellationToken)
    {
        var zone = await OrderDates.ShopTimeZoneAsync(context, storeId, cancellationToken);
        return DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(time.GetUtcNow(), zone).DateTime);
    }

    public static CouponState StateOf(Coupon c, DateOnly today) =>
        !c.IsActive ? CouponState.Inactive
        : c.EndsOn is { } end && today > end ? CouponState.Expired
        : c.MaxUses is { } max && c.UsedCount >= max ? CouponState.UsedUp
        : c.StartsOn is { } start && today < start ? CouponState.Scheduled
        : CouponState.Active;

    public static async Task EnsureCodeIsFreeAsync(
        IApplicationDbContext context, string code, int? exceptId, CancellationToken cancellationToken)
    {
        var normalized = Coupon.NormalizeCode(code);
        if (await context.Coupons.AnyAsync(c => c.Code == normalized && c.Id != (exceptId ?? 0), cancellationToken))
        {
            throw FieldErrors.For("code", "Ce code existe déjà dans votre boutique.");
        }
    }

    /// <summary>The usable coupon of this code, or a field error on "couponCode" saying why not.</summary>
    public static async Task<Coupon> UsableAsync(
        IApplicationDbContext context, string code, DateOnly today, CancellationToken cancellationToken)
    {
        var normalized = Coupon.NormalizeCode(code);
        var coupon = await context.Coupons.FirstOrDefaultAsync(c => c.Code == normalized, cancellationToken)
                     ?? throw FieldErrors.For("couponCode", UnknownCode);

        if (coupon.WhyNotUsable(today) is { } reason)
        {
            throw FieldErrors.For("couponCode", reason);
        }

        return coupon;
    }

    /// <summary>Turns a domain refusal into an error on the right field of the form.</summary>
    public static Coupon Build(Func<Coupon> build)
    {
        try
        {
            return build();
        }
        catch (DomainException ex)
        {
            throw FieldErrors.For(FieldOf(ex.Message), ex.Message);
        }
    }

    private static string FieldOf(string message) =>
        message.StartsWith("Le code", StringComparison.Ordinal) ? "code"
        : message.Contains("date", StringComparison.OrdinalIgnoreCase) ? "endsOn"
        : message.Contains("utilis", StringComparison.OrdinalIgnoreCase) ? "maxUses"
        : "value";
}

/// <summary>Body of create / update.</summary>
public interface ICouponFields
{
    string Code { get; }
    CouponType Type { get; }
    decimal Value { get; }
    DateOnly? StartsOn { get; }
    DateOnly? EndsOn { get; }
    int? MaxUses { get; }
    bool IsActive { get; }
}

public abstract class CouponFieldsValidator<T> : AbstractValidator<T>
    where T : ICouponFields
{
    protected CouponFieldsValidator()
    {
        RuleFor(x => x.Code)
            .NotEmpty().WithMessage("Le code est obligatoire.")
            .Must(code => Coupon.NormalizeCode(code).Length is >= Coupon.CodeMinLength and <= Coupon.CodeMaxLength)
            .WithMessage($"Le code doit faire {Coupon.CodeMinLength} à {Coupon.CodeMaxLength} caractères.")
            .Must(code => Coupon.NormalizeCode(code).All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_'))
            .WithMessage("Le code ne contient que des lettres sans accent, des chiffres, - ou _.")
            .OverridePropertyName("code");
        RuleFor(x => x.Type).IsInEnum().WithMessage("Choisissez un type de réduction.").OverridePropertyName("type");
        RuleFor(x => x.Value)
            .GreaterThan(0).WithMessage("La réduction doit être supérieure à 0.")
            .LessThanOrEqualTo(100).When(x => x.Type == CouponType.Percentage)
            .WithMessage("Un pourcentage ne peut pas dépasser 100.")
            .LessThanOrEqualTo(Coupon.MaxAmount).When(x => x.Type == CouponType.FixedAmount)
            .WithMessage("Le montant est trop élevé.")
            .Must((x, v) => decimal.Round(v, x.Type == CouponType.Percentage ? 2 : 3) == v)
            .WithMessage("Trop de décimales (2 pour un pourcentage, 3 pour un montant).")
            .OverridePropertyName("value");
        RuleFor(x => x.EndsOn)
            .GreaterThanOrEqualTo(x => x.StartsOn).When(x => x.StartsOn is not null && x.EndsOn is not null)
            .WithMessage("La date de fin doit être après la date de début.")
            .OverridePropertyName("endsOn");
        RuleFor(x => x.MaxUses)
            .InclusiveBetween(1, Coupon.MaxUsesLimit).When(x => x.MaxUses is not null)
            .WithMessage("Au moins 1 utilisation (laissez vide pour illimité).")
            .OverridePropertyName("maxUses");
    }
}

// ─── Merchant ────────────────────────────────────────────────────────────────────────────────────────

/// <summary>The shop's coupons, newest first. <paramref name="Search"/>: part of the code.</summary>
public sealed record GetCouponsQuery(int? Page = null, int? PageSize = null, string? Search = null)
    : IRequest<PagedResult<CouponDto>>;

public sealed class GetCouponsQueryHandler : IRequestHandler<GetCouponsQuery, PagedResult<CouponDto>>
{
    private readonly IApplicationDbContext _context;
    private readonly ITenantContext _tenant;
    private readonly TimeProvider _time;

    public GetCouponsQueryHandler(IApplicationDbContext context, ITenantContext tenant, TimeProvider time)
    {
        _context = context;
        _tenant = tenant;
        _time = time;
    }

    public async Task<PagedResult<CouponDto>> Handle(GetCouponsQuery request, CancellationToken cancellationToken)
    {
        var today = await CouponRules.ShopTodayAsync(_context, _tenant.RequiredStoreId, _time, cancellationToken);
        var query = _context.Coupons.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var term = Coupon.NormalizeCode(request.Search);
            query = query.Where(c => c.Code.Contains(term));
        }

        var page = await query
            .OrderByDescending(c => c.Created).ThenByDescending(c => c.Id)
            .ToPagedResultAsync(request.Page, request.PageSize, cancellationToken);

        return new PagedResult<CouponDto>(
            [.. page.Items.Select(c => CouponDto.From(c, today))], page.Page, page.PageSize, page.Total);
    }
}

public sealed record CreateCouponCommand(
    string Code, CouponType Type, decimal Value, DateOnly? StartsOn, DateOnly? EndsOn, int? MaxUses, bool IsActive)
    : IRequest<CouponDto>, ICouponFields;

public sealed class CreateCouponCommandValidator : CouponFieldsValidator<CreateCouponCommand>;

public sealed class CreateCouponCommandHandler : IRequestHandler<CreateCouponCommand, CouponDto>
{
    private readonly IApplicationDbContext _context;
    private readonly ITenantContext _tenant;
    private readonly TimeProvider _time;

    public CreateCouponCommandHandler(IApplicationDbContext context, ITenantContext tenant, TimeProvider time)
    {
        _context = context;
        _tenant = tenant;
        _time = time;
    }

    public async Task<CouponDto> Handle(CreateCouponCommand request, CancellationToken cancellationToken)
    {
        await CouponRules.EnsureCodeIsFreeAsync(_context, request.Code, null, cancellationToken);

        var coupon = CouponRules.Build(() => Coupon.Create(new CouponDetails(
            request.Code, request.Type, request.Value, request.StartsOn, request.EndsOn, request.MaxUses, request.IsActive)));
        _context.Coupons.Add(coupon);
        await _context.SaveChangesAsync(cancellationToken);

        var today = await CouponRules.ShopTodayAsync(_context, _tenant.RequiredStoreId, _time, cancellationToken);
        return CouponDto.From(coupon, today);
    }
}

public sealed record UpdateCouponCommand(
    int Id, string Code, CouponType Type, decimal Value, DateOnly? StartsOn, DateOnly? EndsOn, int? MaxUses, bool IsActive)
    : IRequest<CouponDto>, ICouponFields;

public sealed class UpdateCouponCommandValidator : CouponFieldsValidator<UpdateCouponCommand>;

public sealed class UpdateCouponCommandHandler : IRequestHandler<UpdateCouponCommand, CouponDto>
{
    private readonly IApplicationDbContext _context;
    private readonly ITenantContext _tenant;
    private readonly TimeProvider _time;

    public UpdateCouponCommandHandler(IApplicationDbContext context, ITenantContext tenant, TimeProvider time)
    {
        _context = context;
        _tenant = tenant;
        _time = time;
    }

    public async Task<CouponDto> Handle(UpdateCouponCommand request, CancellationToken cancellationToken)
    {
        var coupon = await _context.Coupons.FirstOrDefaultAsync(c => c.Id == request.Id, cancellationToken)
                     ?? throw CouponRules.NotFound();
        await CouponRules.EnsureCodeIsFreeAsync(_context, request.Code, coupon.Id, cancellationToken);

        CouponRules.Build(() =>
        {
            coupon.Update(new CouponDetails(
                request.Code, request.Type, request.Value, request.StartsOn, request.EndsOn, request.MaxUses, request.IsActive));
            return coupon;
        });
        await _context.SaveChangesAsync(cancellationToken);

        var today = await CouponRules.ShopTodayAsync(_context, _tenant.RequiredStoreId, _time, cancellationToken);
        return CouponDto.From(coupon, today);
    }
}

/// <summary>Deletes a coupon that was never used. A used one is switched off instead (its orders keep their code).</summary>
public sealed record DeleteCouponCommand(int Id) : IRequest;

public sealed class DeleteCouponCommandHandler : IRequestHandler<DeleteCouponCommand>
{
    private readonly IApplicationDbContext _context;

    public DeleteCouponCommandHandler(IApplicationDbContext context)
    {
        _context = context;
    }

    public async Task Handle(DeleteCouponCommand request, CancellationToken cancellationToken)
    {
        var coupon = await _context.Coupons.FirstOrDefaultAsync(c => c.Id == request.Id, cancellationToken)
                     ?? throw CouponRules.NotFound();

        if (coupon.UsedCount > 0)
        {
            throw new DomainException(
                "Ce coupon a déjà été utilisé : désactivez-le plutôt pour garder son historique.");
        }

        _context.Coupons.Remove(coupon);
        await _context.SaveChangesAsync(cancellationToken);
    }
}

// ─── Storefront ──────────────────────────────────────────────────────────────────────────────────────

/// <summary>
/// The customer types a code on the checkout page: is it valid today, and what does it give on their cart?
/// Nothing is reserved: the order checks and counts it again when it is placed.
/// </summary>
public sealed record CheckMyCouponQuery(string Code) : IRequest<CouponPreviewDto>;

public sealed class CheckMyCouponQueryValidator : AbstractValidator<CheckMyCouponQuery>
{
    public CheckMyCouponQueryValidator()
    {
        RuleFor(x => x.Code)
            .NotEmpty().WithMessage("Saisissez un code promo.")
            .MaximumLength(50).WithMessage(CouponRules.UnknownCode)
            .OverridePropertyName("couponCode");
    }
}

public sealed class CheckMyCouponQueryHandler : IRequestHandler<CheckMyCouponQuery, CouponPreviewDto>
{
    private readonly IApplicationDbContext _context;
    private readonly IFileStorage _storage;
    private readonly CurrentCustomer _currentCustomer;
    private readonly ITenantContext _tenant;
    private readonly TimeProvider _time;

    public CheckMyCouponQueryHandler(
        IApplicationDbContext context, IFileStorage storage, CurrentCustomer currentCustomer, ITenantContext tenant, TimeProvider time)
    {
        _context = context;
        _storage = storage;
        _currentCustomer = currentCustomer;
        _tenant = tenant;
        _time = time;
    }

    public async Task<CouponPreviewDto> Handle(CheckMyCouponQuery request, CancellationToken cancellationToken)
    {
        var customer = await _currentCustomer.GetAsync(cancellationToken);
        var today = await CouponRules.ShopTodayAsync(_context, _tenant.RequiredStoreId, _time, cancellationToken);
        var coupon = await CouponRules.UsableAsync(_context, request.Code, today, cancellationToken);

        var cart = await CartRules.ViewAsync(_context, _storage, customer.Id, cancellationToken);
        return new CouponPreviewDto(coupon.Code, coupon.Type, coupon.Value, cart.Subtotal, coupon.DiscountFor(cart.Subtotal));
    }
}

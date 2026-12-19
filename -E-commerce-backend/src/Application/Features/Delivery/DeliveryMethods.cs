using CleanArchitecture.Application.Common.Exceptions;
using CleanArchitecture.Application.Common.Interfaces;
using CleanArchitecture.Application.Common.Models;
using CleanArchitecture.Domain.Constants;
using CleanArchitecture.Domain.Entities;
using CleanArchitecture.Domain.Enums;
using CleanArchitecture.Domain.Exceptions;

namespace CleanArchitecture.Application.Features.Delivery;

// Delivery methods of the CURRENT shop (US-073, D23). Merchant side: permission delivery.manage (Owner, Admin).
// Storefront side: the active methods, for the checkout. Every query goes through the tenant filter.

public sealed record DeliveryMethodDto(
    int Id,
    string Name,
    string? Description,
    DeliveryType Type,
    string Carrier,
    decimal Fee,
    decimal? FreeShippingThreshold,
    IReadOnlyList<string> Governorates,
    int? MinDays,
    int? MaxDays,
    string? EstimatedDelay,
    bool IsActive,
    int SortOrder)
{
    internal static DeliveryMethodDto From(DeliveryMethod d) =>
        new(d.Id, d.Name, d.Description, d.Type, d.Carrier, d.Fee, d.FreeShippingThreshold, d.Governorates,
            d.MinDays, d.MaxDays, d.EstimatedDelay, d.IsActive, d.SortOrder);
}

/// <summary>
/// What the storefront shows (active methods only). The checkout offers a method only when the governorate of the
/// chosen address is in <see cref="Governorates"/>; the server checks it again when the order is placed.
/// </summary>
public sealed record PublicDeliveryMethodDto(
    int Id,
    string Name,
    string? Description,
    DeliveryType Type,
    decimal Fee,
    decimal? FreeShippingThreshold,
    IReadOnlyList<string> Governorates,
    string? EstimatedDelay);

internal static class DeliveryMethodRules
{
    public static ResourceNotFoundException NotFound() => new("Ce mode de livraison est introuvable.");

    public static async Task EnsureNameIsFreeAsync(
        IApplicationDbContext context, string name, int? exceptId, CancellationToken cancellationToken)
    {
        var normalized = name.Trim().ToLower();
        if (await context.DeliveryMethods.AnyAsync(d => d.Name.ToLower() == normalized && d.Id != (exceptId ?? 0), cancellationToken))
        {
            throw FieldErrors.For("name", "Un mode de livraison porte déjà ce nom.");
        }
    }

    public static DeliveryMethodDetails Details(IDeliveryMethodFields f) =>
        new(f.Name, f.Description, f.Type, f.Carrier, f.Fee, f.FreeShippingThreshold, f.Governorates,
            f.MinDays, f.MaxDays, f.IsActive, f.SortOrder);
}

/// <summary>Body of create / update.</summary>
public interface IDeliveryMethodFields
{
    string Name { get; }
    string? Description { get; }
    DeliveryType Type { get; }
    string Carrier { get; }
    decimal Fee { get; }
    decimal? FreeShippingThreshold { get; }
    IReadOnlyList<string> Governorates { get; }
    int? MinDays { get; }
    int? MaxDays { get; }
    bool IsActive { get; }
    int SortOrder { get; }
}

public abstract class DeliveryMethodFieldsValidator<T> : AbstractValidator<T>
    where T : IDeliveryMethodFields
{
    protected DeliveryMethodFieldsValidator()
    {
        RuleFor(x => x.Name)
            .NotEmpty().WithMessage("Le nom est obligatoire.")
            .MaximumLength(DeliveryMethod.NameMaxLength).WithMessage($"Le nom est trop long ({DeliveryMethod.NameMaxLength} caractères maximum).")
            .OverridePropertyName("name");
        RuleFor(x => x.Description)
            .MaximumLength(DeliveryMethod.DescriptionMaxLength)
            .WithMessage($"La description est trop longue ({DeliveryMethod.DescriptionMaxLength} caractères maximum).")
            .OverridePropertyName("description");
        RuleFor(x => x.Type)
            .IsInEnum().WithMessage("Choisissez un type de livraison.")
            .OverridePropertyName("type");
        RuleFor(x => x.Carrier)
            .NotEmpty().WithMessage("Indiquez qui assure la livraison.")
            .MaximumLength(DeliveryMethod.CarrierMaxLength)
            .WithMessage($"Le transporteur est trop long ({DeliveryMethod.CarrierMaxLength} caractères maximum).")
            .OverridePropertyName("carrier");
        RuleFor(x => x.Fee)
            .GreaterThanOrEqualTo(0).WithMessage("Les frais ne peuvent pas être négatifs.")
            .LessThanOrEqualTo(DeliveryMethod.MaxAmount).WithMessage("Les frais sont trop élevés.")
            .Must(fee => decimal.Round(fee, 3) == fee).WithMessage("Les frais ont au plus 3 décimales (millimes).")
            .OverridePropertyName("fee");
        RuleFor(x => x.FreeShippingThreshold)
            .GreaterThan(0m).WithMessage("Le montant doit être supérieur à 0 (laissez vide si la livraison n'est jamais gratuite).")
            .LessThanOrEqualTo(DeliveryMethod.MaxAmount).WithMessage("Le montant est trop élevé.")
            .Must(t => t is null || decimal.Round(t.Value, 3) == t.Value).WithMessage("Le montant a au plus 3 décimales (millimes).")
            .OverridePropertyName("freeShippingThreshold");
        RuleFor(x => x.Governorates)
            .Must(g => g is { Count: > 0 }).WithMessage("Choisissez au moins un gouvernorat de livraison.")
            .Must(g => g is null || g.All(v => TunisianGovernorates.Find(v) is not null))
            .WithMessage("Choisissez les gouvernorats dans la liste.")
            .OverridePropertyName("governorates");
        RuleFor(x => x.MinDays)
            .NotNull().When(x => x.MaxDays is not null, ApplyConditionTo.CurrentValidator).WithMessage("Indiquez aussi le délai minimum.")
            .InclusiveBetween(0, DeliveryMethod.DaysLimit).WithMessage($"Entre 0 et {DeliveryMethod.DaysLimit} jours.")
            .OverridePropertyName("minDays");
        RuleFor(x => x.MaxDays)
            .NotNull().When(x => x.MinDays is not null, ApplyConditionTo.CurrentValidator).WithMessage("Indiquez aussi le délai maximum.")
            .InclusiveBetween(0, DeliveryMethod.DaysLimit).WithMessage($"Entre 0 et {DeliveryMethod.DaysLimit} jours.")
            .GreaterThanOrEqualTo(x => x.MinDays).When(x => x.MinDays is not null, ApplyConditionTo.CurrentValidator)
            .WithMessage("Le délai maximum ne peut pas être inférieur au minimum.")
            .OverridePropertyName("maxDays");
        RuleFor(x => x.SortOrder)
            .InclusiveBetween(0, 1000).WithMessage("L'ordre doit être compris entre 0 et 1000.")
            .OverridePropertyName("sortOrder");
    }
}

// ─── Merchant ────────────────────────────────────────────────────────────────────────────────────────

public sealed record GetDeliveryMethodsQuery : IRequest<IReadOnlyList<DeliveryMethodDto>>;

public sealed class GetDeliveryMethodsQueryHandler : IRequestHandler<GetDeliveryMethodsQuery, IReadOnlyList<DeliveryMethodDto>>
{
    private readonly IApplicationDbContext _context;

    public GetDeliveryMethodsQueryHandler(IApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<IReadOnlyList<DeliveryMethodDto>> Handle(GetDeliveryMethodsQuery request, CancellationToken cancellationToken)
    {
        var methods = await _context.DeliveryMethods.AsNoTracking()
            .OrderBy(d => d.SortOrder).ThenBy(d => d.Name)
            .ToListAsync(cancellationToken);

        return [.. methods.Select(DeliveryMethodDto.From)];
    }
}

public sealed record CreateDeliveryMethodCommand(
    string Name,
    string? Description,
    DeliveryType Type,
    string Carrier,
    decimal Fee,
    decimal? FreeShippingThreshold,
    IReadOnlyList<string> Governorates,
    int? MinDays,
    int? MaxDays,
    bool IsActive,
    int SortOrder)
    : IRequest<DeliveryMethodDto>, IDeliveryMethodFields;

public sealed class CreateDeliveryMethodCommandValidator : DeliveryMethodFieldsValidator<CreateDeliveryMethodCommand>;

public sealed class CreateDeliveryMethodCommandHandler : IRequestHandler<CreateDeliveryMethodCommand, DeliveryMethodDto>
{
    private readonly IApplicationDbContext _context;

    public CreateDeliveryMethodCommandHandler(IApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<DeliveryMethodDto> Handle(CreateDeliveryMethodCommand request, CancellationToken cancellationToken)
    {
        if (await _context.DeliveryMethods.CountAsync(cancellationToken) >= DeliveryMethod.MaxPerStore)
        {
            throw new DomainException($"Une boutique peut avoir {DeliveryMethod.MaxPerStore} modes de livraison au maximum.");
        }

        await DeliveryMethodRules.EnsureNameIsFreeAsync(_context, request.Name, exceptId: null, cancellationToken);

        // StoreId is set from the current shop by the persistence layer.
        var method = DeliveryMethod.Create(DeliveryMethodRules.Details(request));
        _context.DeliveryMethods.Add(method);
        await _context.SaveChangesAsync(cancellationToken);

        return DeliveryMethodDto.From(method);
    }
}

public sealed record UpdateDeliveryMethodCommand(
    int Id,
    string Name,
    string? Description,
    DeliveryType Type,
    string Carrier,
    decimal Fee,
    decimal? FreeShippingThreshold,
    IReadOnlyList<string> Governorates,
    int? MinDays,
    int? MaxDays,
    bool IsActive,
    int SortOrder)
    : IRequest<DeliveryMethodDto>, IDeliveryMethodFields;

public sealed class UpdateDeliveryMethodCommandValidator : DeliveryMethodFieldsValidator<UpdateDeliveryMethodCommand>;

public sealed class UpdateDeliveryMethodCommandHandler : IRequestHandler<UpdateDeliveryMethodCommand, DeliveryMethodDto>
{
    private readonly IApplicationDbContext _context;

    public UpdateDeliveryMethodCommandHandler(IApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<DeliveryMethodDto> Handle(UpdateDeliveryMethodCommand request, CancellationToken cancellationToken)
    {
        var method = await _context.DeliveryMethods.FirstOrDefaultAsync(d => d.Id == request.Id, cancellationToken)
                     ?? throw DeliveryMethodRules.NotFound();

        await DeliveryMethodRules.EnsureNameIsFreeAsync(_context, request.Name, exceptId: method.Id, cancellationToken);

        method.Update(DeliveryMethodRules.Details(request));
        await _context.SaveChangesAsync(cancellationToken);

        return DeliveryMethodDto.From(method);
    }
}

/// <summary>Orders keep their own copy of the method's name and fee, so deleting a method changes no order.</summary>
public sealed record DeleteDeliveryMethodCommand(int Id) : IRequest;

public sealed class DeleteDeliveryMethodCommandHandler : IRequestHandler<DeleteDeliveryMethodCommand>
{
    private readonly IApplicationDbContext _context;

    public DeleteDeliveryMethodCommandHandler(IApplicationDbContext context)
    {
        _context = context;
    }

    public async Task Handle(DeleteDeliveryMethodCommand request, CancellationToken cancellationToken)
    {
        var method = await _context.DeliveryMethods.FirstOrDefaultAsync(d => d.Id == request.Id, cancellationToken)
                     ?? throw DeliveryMethodRules.NotFound();

        _context.DeliveryMethods.Remove(method);
        await _context.SaveChangesAsync(cancellationToken);
    }
}

// ─── Storefront ──────────────────────────────────────────────────────────────────────────────────────

public sealed record GetPublicDeliveryMethodsQuery : IRequest<IReadOnlyList<PublicDeliveryMethodDto>>;

public sealed class GetPublicDeliveryMethodsQueryHandler : IRequestHandler<GetPublicDeliveryMethodsQuery, IReadOnlyList<PublicDeliveryMethodDto>>
{
    private readonly IApplicationDbContext _context;

    public GetPublicDeliveryMethodsQueryHandler(IApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<IReadOnlyList<PublicDeliveryMethodDto>> Handle(GetPublicDeliveryMethodsQuery request, CancellationToken cancellationToken)
    {
        var methods = await _context.DeliveryMethods.AsNoTracking()
            .Where(d => d.IsActive)
            .OrderBy(d => d.SortOrder).ThenBy(d => d.Name)
            .ToListAsync(cancellationToken);

        return
        [
            .. methods.Select(d => new PublicDeliveryMethodDto(
                d.Id, d.Name, d.Description, d.Type, d.Fee, d.FreeShippingThreshold, d.Governorates, d.EstimatedDelay)),
        ];
    }
}

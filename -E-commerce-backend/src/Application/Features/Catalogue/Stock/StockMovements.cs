using CleanArchitecture.Application.Common.Exceptions;
using CleanArchitecture.Application.Common.Interfaces;
using CleanArchitecture.Application.Common.Models;
using CleanArchitecture.Domain.Entities;
using CleanArchitecture.Domain.Enums;

namespace CleanArchitecture.Application.Features.Catalogue.Stock;

/// <summary>One line of the stock history. Quantity is signed (+ entry, − exit).</summary>
public sealed record StockMovementDto(
    int Id,
    DateTimeOffset Created,
    StockMovementType Type,
    int Quantity,
    int StockAfter,
    int? VariantId,
    string? VariantLabel,
    string? Reason,
    string? Reference,
    string? CreatedByName);

/// <summary>
/// Records a stock movement (spec module 9, US-035, US-017). Quantity: for In and Out the number of units
/// (positive); for Adjustment the stock actually counted. A reason is required for exits and adjustments,
/// so every unit that leaves without a sale is explained.
/// </summary>
public sealed record RecordStockMovementCommand(
    int ProductId, int? VariantId, StockMovementType Type, int Quantity, string? Reason, string? Reference)
    : IRequest<StockMovementDto>;

public sealed class RecordStockMovementCommandValidator : AbstractValidator<RecordStockMovementCommand>
{
    public const int MaxQuantity = 1_000_000;

    public RecordStockMovementCommandValidator()
    {
        RuleFor(c => c.Type)
            .IsInEnum().WithMessage("Type de mouvement invalide.")
            .OverridePropertyName("type");

        RuleFor(c => c.Quantity)
            .InclusiveBetween(1, MaxQuantity)
            .When(c => c.Type != StockMovementType.Adjustment)
            .WithMessage("La quantité doit être un nombre entier entre 1 et 1 000 000.")
            .OverridePropertyName("quantity");

        RuleFor(c => c.Quantity)
            .InclusiveBetween(0, MaxQuantity)
            .When(c => c.Type == StockMovementType.Adjustment)
            .WithMessage("Le stock compté doit être un nombre entier entre 0 et 1 000 000.")
            .OverridePropertyName("quantity");

        RuleFor(c => c.Reason)
            .NotEmpty()
            .When(c => c.Type != StockMovementType.In)
            .WithMessage("Indiquez le motif (casse, perte, inventaire…).")
            .OverridePropertyName("reason");

        RuleFor(c => c.Reason)
            .MaximumLength(StockMovement.ReasonMaxLength)
            .WithMessage($"Le motif est trop long ({StockMovement.ReasonMaxLength} caractères maximum).")
            .OverridePropertyName("reason");

        RuleFor(c => c.Reference)
            .MaximumLength(StockMovement.ReferenceMaxLength)
            .WithMessage($"La référence est trop longue ({StockMovement.ReferenceMaxLength} caractères maximum).")
            .OverridePropertyName("reference");
    }
}

public sealed class RecordStockMovementCommandHandler : IRequestHandler<RecordStockMovementCommand, StockMovementDto>
{
    private readonly StockLedger _ledger;
    private readonly IUserAccounts _accounts;

    public RecordStockMovementCommandHandler(StockLedger ledger, IUserAccounts accounts)
    {
        _ledger = ledger;
        _accounts = accounts;
    }

    public async Task<StockMovementDto> Handle(RecordStockMovementCommand request, CancellationToken cancellationToken)
    {
        var movement = await _ledger.ApplyAsync(
            new StockChange(request.ProductId, request.VariantId, request.Type, request.Quantity, request.Reason, request.Reference),
            cancellationToken);

        var names = await StockNames.ForAsync(_accounts, [movement.CreatedBy], cancellationToken);
        return StockNames.ToDto(movement, names);
    }
}

/// <summary>A product's stock history, newest first, paginated. Optional filters: variant, type.</summary>
public sealed record GetStockMovementsQuery(
    int ProductId, int? VariantId = null, StockMovementType? Type = null, int? Page = null, int? PageSize = null)
    : IRequest<PagedResult<StockMovementDto>>;

public sealed class GetStockMovementsQueryHandler : IRequestHandler<GetStockMovementsQuery, PagedResult<StockMovementDto>>
{
    private readonly IApplicationDbContext _context;
    private readonly IUserAccounts _accounts;

    public GetStockMovementsQueryHandler(IApplicationDbContext context, IUserAccounts accounts)
    {
        _context = context;
        _accounts = accounts;
    }

    public async Task<PagedResult<StockMovementDto>> Handle(GetStockMovementsQuery request, CancellationToken cancellationToken)
    {
        // Tenant filter: a product of another shop is not found (404), so its history is never shown.
        if (!await _context.Products.AnyAsync(p => p.Id == request.ProductId, cancellationToken))
        {
            throw new ResourceNotFoundException("Ce produit est introuvable.");
        }

        var query = _context.StockMovements.AsNoTracking().Where(m => m.ProductId == request.ProductId);

        if (request.VariantId is { } variantId)
        {
            query = query.Where(m => m.VariantId == variantId);
        }

        if (request.Type is { } type)
        {
            query = query.Where(m => m.Type == type);
        }

        var page = await query
            .OrderByDescending(m => m.Created)
            .ThenByDescending(m => m.Id)
            .ToPagedResultAsync(request.Page, request.PageSize, cancellationToken);

        var names = await StockNames.ForAsync(_accounts, [.. page.Items.Select(m => m.CreatedBy)], cancellationToken);

        return new PagedResult<StockMovementDto>(
            [.. page.Items.Select(m => StockNames.ToDto(m, names))], page.Page, page.PageSize, page.Total);
    }
}

internal static class StockNames
{
    /// <summary>Full names of the users who recorded the movements (CreatedBy = user id, set by the audit interceptor).</summary>
    public static async Task<IReadOnlyDictionary<string, AccountSummary>> ForAsync(
        IUserAccounts accounts, IEnumerable<string?> userIds, CancellationToken cancellationToken)
    {
        var ids = userIds.Where(id => !string.IsNullOrEmpty(id)).Select(id => id!).Distinct().ToList();
        return ids.Count == 0
            ? new Dictionary<string, AccountSummary>()
            : await accounts.GetSummariesAsync(ids, cancellationToken);
    }

    public static StockMovementDto ToDto(StockMovement m, IReadOnlyDictionary<string, AccountSummary> names) => new(
        m.Id, m.Created, m.Type, m.Quantity, m.StockAfter, m.VariantId, m.VariantLabel, m.Reason, m.Reference,
        m.CreatedBy is not null && names.TryGetValue(m.CreatedBy, out var person) ? person.FullName : null);
}

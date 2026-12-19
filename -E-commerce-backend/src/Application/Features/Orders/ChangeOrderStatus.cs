using CleanArchitecture.Application.Common.Auditing;
using CleanArchitecture.Application.Common.Exceptions;
using CleanArchitecture.Application.Common.Interfaces;
using CleanArchitecture.Application.Features.Catalogue.Stock;
using CleanArchitecture.Application.Features.Notifications;
using CleanArchitecture.Domain.Constants;
using CleanArchitecture.Domain.Entities;
using CleanArchitecture.Domain.Enums;
using CleanArchitecture.Domain.Exceptions;

namespace CleanArchitecture.Application.Features.Orders;

/// <param name="Order">The order as it is after the change.</param>
/// <param name="Notices">Lines whose stock could not be put back (product or option deleted since).</param>
public sealed record OrderStatusChangedDto(MerchantOrderDto Order, IReadOnlyList<string> Notices);

/// <summary>
/// Moves an order of the current shop to another status (US-020/022, D29) and does what goes with it, in ONE
/// transaction: stock taken at confirmation, given back on cancellation or (if asked) on return (D30, US-036),
/// payment status, history line, audit line.
/// </summary>
/// <param name="From">The status the user saw. If the order changed meanwhile (another user, a double click), the
/// request is refused with 409 instead of being applied twice.</param>
/// <param name="Restock">For a return: put the units back in stock (default yes). Ignored otherwise.</param>
public sealed record ChangeOrderStatusCommand(int Number, OrderStatus From, OrderStatus To, string? Note, bool? Restock)
    : IRequest<OrderStatusChangedDto>;

public sealed class ChangeOrderStatusCommandValidator : AbstractValidator<ChangeOrderStatusCommand>
{
    public ChangeOrderStatusCommandValidator()
    {
        RuleFor(x => x.From).IsInEnum().OverridePropertyName("from");
        RuleFor(x => x.To).IsInEnum().WithMessage("Statut inconnu.").OverridePropertyName("to");
        RuleFor(x => x.Note)
            .MaximumLength(OrderStatusHistory.NoteMaxLength)
            .WithMessage($"La note est trop longue ({OrderStatusHistory.NoteMaxLength} caractères maximum).")
            .OverridePropertyName("note");
    }
}

public sealed class ChangeOrderStatusCommandHandler : IRequestHandler<ChangeOrderStatusCommand, OrderStatusChangedDto>
{
    private readonly IApplicationDbContext _context;
    private readonly StockLedger _ledger;
    private readonly MerchantOrderReader _reader;
    private readonly AuditTrail _audit;
    private readonly ITenantContext _tenant;
    private readonly IUser _user;
    private readonly TimeProvider _time;
    private readonly OrderNotifier _notifier;

    public ChangeOrderStatusCommandHandler(
        IApplicationDbContext context, StockLedger ledger, MerchantOrderReader reader, AuditTrail audit,
        ITenantContext tenant, IUser user, TimeProvider time, OrderNotifier notifier)
    {
        _notifier = notifier;
        _context = context;
        _ledger = ledger;
        _reader = reader;
        _audit = audit;
        _tenant = tenant;
        _user = user;
        _time = time;
    }

    public async Task<OrderStatusChangedDto> Handle(ChangeOrderStatusCommand request, CancellationToken cancellationToken)
    {
        var userId = _user.Id ?? throw new UnauthorizedAccessException();
        var notices = new List<string>();

        await _context.ExecuteInTransactionAsync(async () =>
        {
            // The same lock as the checkout: status changes and checkouts of this shop run one at a time, so the
            // available stock (stock − units in Pending orders, D22) is always right, and two people changing the
            // same order are handled one after the other.
            await _context.AcquireCheckoutLockAsync(cancellationToken);

            var order = await _context.Orders
                            .Include(o => o.Items)
                            .Include(o => o.Payment)
                            .FirstOrDefaultAsync(o => o.Number == request.Number, cancellationToken)
                        ?? throw MerchantOrderReader.NotFound();

            if (order.Status != request.From)
            {
                throw new ConflictException(
                    $"La commande {order.Reference} est maintenant « {OrderWorkflow.Label(order.Status)} ». "
                    + "Rechargez la page avant de la modifier.");
            }

            var now = _time.GetUtcNow();
            var change = order.ChangeStatus(request.To, userId, request.Note, request.Restock ?? true, now);

            switch (change.Stock)
            {
                case OrderStockAction.Deduct:
                    await DeductAsync(order, cancellationToken);
                    order.MarkStockDeducted(now);
                    break;
                case OrderStockAction.Restore:
                    notices.AddRange(await RestoreAsync(order, change.To, cancellationToken));
                    order.MarkStockRestored(now);
                    break;
            }

            _audit.Add(new AuditEntry(
                AuditActions.OrderStatusChanged, userId, UserName: null, IpAddress: null, _tenant.StoreId,
                EntityType: nameof(Order), EntityId: order.Number.ToString(System.Globalization.CultureInfo.InvariantCulture),
                NewValues: AuditTrail.Details(new { from = change.From, to = change.To, stock = change.Stock })));

            // The customer's email / SMS (D32), saved with the change: a refused or rolled-back change sends nothing.
            await _notifier.AddForStatusChangeAsync(order, change.To, now, cancellationToken);

            await _context.SaveChangesAsync(cancellationToken);
            return true;
        }, cancellationToken);

        return new OrderStatusChangedDto(await _reader.ReadAsync(request.Number, cancellationToken), notices);
    }

    /// <summary>One stock exit per line; any problem (stock too low, product deleted) cancels the whole confirmation.</summary>
    private async Task DeductAsync(Order order, CancellationToken cancellationToken)
    {
        foreach (var item in order.Items.OrderBy(i => i.Id))
        {
            var name = ItemName(item);
            if (item.ProductId is not { } productId)
            {
                throw new DomainException(
                    $"« {name} » a été supprimé du catalogue : la commande ne peut pas être confirmée. Vous pouvez l'annuler.");
            }

            if (item.VariantLabel is not null && item.VariantId is null)
            {
                throw new DomainException(
                    $"L'option de « {name} » n'existe plus : la commande ne peut pas être confirmée. Vous pouvez l'annuler.");
            }

            try
            {
                await _ledger.ApplyWithinTransactionAsync(
                    new StockChange(productId, item.VariantId, StockMovementType.Out, item.Quantity,
                        $"Vente — commande {order.Reference}", order.Reference),
                    cancellationToken);
            }
            catch (DomainException exception)
            {
                throw new DomainException($"« {name} » : {exception.Message}");
            }
            catch (ResourceNotFoundException)
            {
                throw new DomainException(
                    $"« {name} » n'existe plus dans le catalogue : la commande ne peut pas être confirmée. Vous pouvez l'annuler.");
            }
        }
    }

    /// <summary>One stock entry per line. Lines whose product or option was deleted are skipped and reported.</summary>
    private async Task<IReadOnlyList<string>> RestoreAsync(Order order, OrderStatus to, CancellationToken cancellationToken)
    {
        var skipped = new List<string>();
        var reason = to == OrderStatus.Returned
            ? $"Retour — commande {order.Reference}"
            : $"Annulation — commande {order.Reference}";

        foreach (var item in order.Items.OrderBy(i => i.Id))
        {
            var name = ItemName(item);
            if (item.ProductId is not { } productId || (item.VariantLabel is not null && item.VariantId is null))
            {
                skipped.Add($"« {name} » n'existe plus dans le catalogue : son stock n'a pas été remis.");
                continue;
            }

            try
            {
                await _ledger.ApplyWithinTransactionAsync(
                    new StockChange(productId, item.VariantId, StockMovementType.In, item.Quantity, reason, order.Reference),
                    cancellationToken);
            }
            catch (ResourceNotFoundException)
            {
                skipped.Add($"« {name} » n'existe plus dans le catalogue : son stock n'a pas été remis.");
            }
        }

        return skipped;
    }

    private static string ItemName(OrderItem item) =>
        item.VariantLabel is null ? item.ProductName : $"{item.ProductName} ({item.VariantLabel})";
}

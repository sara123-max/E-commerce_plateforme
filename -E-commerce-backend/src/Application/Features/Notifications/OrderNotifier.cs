using System.Globalization;
using System.Text;
using CleanArchitecture.Application.Common.Interfaces;
using CleanArchitecture.Application.Features.Orders;
using CleanArchitecture.Domain.Constants;
using CleanArchitecture.Domain.Entities;
using CleanArchitecture.Domain.Enums;

namespace CleanArchitecture.Application.Features.Notifications;

/// <summary>
/// Creates the notifications of an order event (D32). It only ADDS rows to the context: the caller saves them in the
/// same transaction as the order change, so a rolled-back change never leaves a notification behind, and a saved change
/// always has its notifications. Emails and SMS are sent later by the background worker (<see cref="NotificationDispatcher"/>).
/// - new order: in-app for every active staff member allowed to read orders, + one email to the shop (US-049);
/// - confirmed / shipped / delivered / cancelled: one email to the customer (if they have an email),
///   + one SMS at confirmation (if they have a phone, US-050).
/// No message contains a password, a code or a payment detail.
/// </summary>
public sealed class OrderNotifier
{
    private static readonly CultureInfo French = CultureInfo.GetCultureInfo("fr-FR");

    private readonly IApplicationDbContext _context;
    private readonly IUserAccounts _accounts;
    private readonly ITenantContext _tenant;

    public OrderNotifier(IApplicationDbContext context, IUserAccounts accounts, ITenantContext tenant)
    {
        _context = context;
        _accounts = accounts;
        _tenant = tenant;
    }

    /// <summary>Dashboard page of an order (the in-app notification's link).</summary>
    public static string OrderLink(int number) => $"/dashboard/orders/{number}";

    /// <summary>"157,000 TND" (3 decimals, French separators).</summary>
    public static string Money(decimal amount) => amount.ToString("N3", French) + " TND";

    public async Task AddForNewOrderAsync(Order order, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var store = await ShopAsync(cancellationToken);

        // Tenant-filtered: the members of THIS shop only.
        var members = await _context.StoreMembers.AsNoTracking()
            .Where(m => m.Status == MemberStatus.Active)
            .Select(m => new { m.UserId, m.Role })
            .ToListAsync(cancellationToken);

        var title = $"Nouvelle commande {order.Reference}";
        var body = $"{order.CustomerName} — {Money(order.Total)} — paiement à la livraison";
        foreach (var member in members.Where(m => RolePermissions.Has(m.Role, Permissions.OrdersRead)))
        {
            _context.Notifications.Add(Notification.InApp(
                member.UserId, NotificationType.NewOrder, title, body, OrderLink(order.Number), order.Number,
                $"order:{order.Number}:new:inapp:{member.UserId}", now));
        }

        // The shop's contact email; until the shop settings screen exists, the Owner's login email.
        var shopEmail = store.Email;
        if (string.IsNullOrWhiteSpace(shopEmail))
        {
            var ownerId = members.Where(m => m.Role == StoreRole.Owner).Select(m => m.UserId).FirstOrDefault();
            shopEmail = ownerId is null ? null : (await _accounts.GetAccountAsync(ownerId, cancellationToken))?.Email;
        }

        if (!string.IsNullOrWhiteSpace(shopEmail))
        {
            _context.Notifications.Add(Notification.Email(
                shopEmail, NotificationType.NewOrder, $"Nouvelle commande {order.Reference} — {store.Name}",
                ShopEmailBody(order, store.TimeZone), order.Number, $"order:{order.Number}:new:email", now));
        }
    }

    public async Task AddForStatusChangeAsync(Order order, OrderStatus to, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var type = to switch
        {
            OrderStatus.Confirmed => NotificationType.OrderConfirmed,
            OrderStatus.Shipped => NotificationType.OrderShipped,
            OrderStatus.Delivered => NotificationType.OrderDelivered,
            OrderStatus.Cancelled => NotificationType.OrderCancelled,
            // Preparing and Returned: no message to the customer (D32).
            _ => (NotificationType?)null,
        };

        if (type is null)
        {
            return;
        }

        var store = await ShopAsync(cancellationToken);
        var key = $"order:{order.Number}:{to}";

        if (!string.IsNullOrWhiteSpace(order.CustomerEmail))
        {
            var (subject, text) = CustomerEmail(type.Value, order, store.Name);
            _context.Notifications.Add(Notification.Email(
                order.CustomerEmail, type.Value, subject, text, order.Number, $"{key}:email", now));
        }

        if (type == NotificationType.OrderConfirmed && !string.IsNullOrWhiteSpace(order.CustomerPhone))
        {
            _context.Notifications.Add(Notification.Sms(
                order.CustomerPhone, type.Value,
                $"{store.Name} : votre commande {order.Reference} est confirmée. "
                + $"Montant à payer à la livraison : {Money(order.Total)}.",
                order.Number, $"{key}:sms", now));
        }
    }

    private async Task<ShopInfo> ShopAsync(CancellationToken cancellationToken)
    {
        var storeId = _tenant.RequiredStoreId;
        var shop = await _context.Stores.AsNoTracking()
            .Where(s => s.Id == storeId)
            .Select(s => new { s.Name, s.Email })
            .SingleAsync(cancellationToken);
        var zone = await OrderDates.ShopTimeZoneAsync(_context, storeId, cancellationToken);
        return new ShopInfo(shop.Name, shop.Email, zone);
    }

    private sealed record ShopInfo(string Name, string? Email, TimeZoneInfo TimeZone);

    private static string ShopEmailBody(Order order, TimeZoneInfo zone)
    {
        var placedAt = TimeZoneInfo.ConvertTime(order.PlacedAt, zone);
        var text = new StringBuilder()
            .AppendLine(CultureInfo.InvariantCulture, $"Nouvelle commande {order.Reference} du {placedAt.ToString("dd/MM/yyyy à HH:mm", French)}.")
            .AppendLine()
            .AppendLine(CultureInfo.InvariantCulture, $"Client : {order.CustomerName}")
            .AppendLine(CultureInfo.InvariantCulture, $"Livraison : {order.ShippingFullName}, {order.ShippingStreet}, {order.ShippingCity} ({order.ShippingGovernorate}) — {order.ShippingPhone}")
            .AppendLine(CultureInfo.InvariantCulture, $"Mode de livraison : {order.DeliveryMethodName}")
            .AppendLine()
            .AppendLine("Articles :");

        foreach (var item in order.Items)
        {
            var name = item.VariantLabel is null ? item.ProductName : $"{item.ProductName} ({item.VariantLabel})";
            text.AppendLine(CultureInfo.InvariantCulture, $"- {item.Quantity} × {name} : {Money(item.LineTotal)}");
        }

        text.AppendLine()
            .AppendLine(CultureInfo.InvariantCulture, $"Total à encaisser à la livraison : {Money(order.Total)}");

        if (!string.IsNullOrWhiteSpace(order.CustomerNote))
        {
            text.AppendLine(CultureInfo.InvariantCulture, $"Note du client : {order.CustomerNote}");
        }

        return text.AppendLine().Append("Confirmez-la depuis votre tableau de bord, rubrique Commandes.").ToString();
    }

    private static (string Subject, string Body) CustomerEmail(NotificationType type, Order order, string shopName)
    {
        var hello = $"Bonjour {order.CustomerName},";
        var signature = $"\n\nMerci pour votre confiance,\n{shopName}";

        return type switch
        {
            NotificationType.OrderConfirmed => (
                $"Votre commande {order.Reference} est confirmée",
                $"{hello}\n\nVotre commande {order.Reference} est confirmée et sera bientôt préparée.\n"
                + $"Montant à payer à la livraison : {Money(order.Total)}.\n"
                + "Vous pouvez la suivre dans votre espace client." + signature),
            NotificationType.OrderShipped => (
                $"Votre commande {order.Reference} est expédiée",
                $"{hello}\n\nVotre commande {order.Reference} a été remise au livreur ({order.DeliveryMethodName}).\n"
                + $"Préparez {Money(order.Total)} pour le paiement à la livraison." + signature),
            NotificationType.OrderDelivered => (
                $"Votre commande {order.Reference} est livrée",
                $"{hello}\n\nVotre commande {order.Reference} a été livrée. Nous espérons qu'elle vous plaît !" + signature),
            _ => (
                $"Votre commande {order.Reference} est annulée",
                $"{hello}\n\nVotre commande {order.Reference} a été annulée. "
                + "Pour toute question, contactez la boutique." + signature),
        };
    }
}

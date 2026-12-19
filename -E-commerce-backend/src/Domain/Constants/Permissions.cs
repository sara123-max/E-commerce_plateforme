namespace CleanArchitecture.Domain.Constants;

/// <summary>
/// Shop permission codes (decision D11: permissions live in code, not in database tables).
/// The mapping role -> permissions is in <see cref="RolePermissions"/>.
/// </summary>
public static class Permissions
{
    /// <summary>Dashboard KPIs, including revenue.</summary>
    public const string DashboardView = "dashboard.view";

    /// <summary>Shop settings, including notification settings.</summary>
    public const string StoreSettingsManage = "store.settings.manage";
    /// <summary>Theme and homepage sections (US-072).</summary>
    public const string ThemesManage = "themes.manage";
    public const string PagesManage = "pages.manage";
    /// <summary>Delivery methods and fees (US-073).</summary>
    public const string DeliveryManage = "delivery.manage";
    public const string NewsletterManage = "newsletter.manage";
    public const string MembersManage = "members.manage";
    /// <summary>Choose / renew / cancel the shop's plan. Owner only.</summary>
    public const string SubscriptionManage = "subscription.manage";
    /// <summary>See the subscription state, the plan's limits and the usage (every role, D50).</summary>
    public const string SubscriptionRead = "subscription.read";
    public const string AuditRead = "audit.read";

    public const string ProductsRead = "products.read";
    public const string ProductsWrite = "products.write";
    /// <summary>Categories and brands.</summary>
    public const string CategoriesWrite = "categories.write";
    public const string InventoryManage = "inventory.manage";
    public const string CouponsManage = "coupons.manage";
    public const string ReviewsModerate = "reviews.moderate";

    public const string OrdersRead = "orders.read";
    public const string OrdersStatusUpdate = "orders.status.update";
    public const string OrdersComment = "orders.comment";
    /// <summary>Generate the PDF invoice (spec 4.5).</summary>
    public const string OrdersInvoice = "orders.invoice";

    public const string CustomersRead = "customers.read";
    /// <summary>Edit a customer's profile, block them, add internal notes (spec 4.8).</summary>
    public const string CustomersManage = "customers.manage";
    /// <summary>Answer messages from the storefront contact form (decision D16).</summary>
    public const string MessagesReply = "messages.reply";

    /// <summary>Every permission code, in a stable order.</summary>
    public static readonly IReadOnlyList<string> All =
    [
        DashboardView,
        StoreSettingsManage, ThemesManage, PagesManage, DeliveryManage, NewsletterManage,
        MembersManage, SubscriptionManage, SubscriptionRead, AuditRead,
        ProductsRead, ProductsWrite, CategoriesWrite, InventoryManage, CouponsManage, ReviewsModerate,
        OrdersRead, OrdersStatusUpdate, OrdersComment, OrdersInvoice,
        CustomersRead, CustomersManage, MessagesReply,
    ];
}

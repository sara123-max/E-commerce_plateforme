namespace CleanArchitecture.Domain.Constants;

/// <summary>
/// Fixed mapping of the 5 shop roles to their permissions (decision D11, spec 4.3.2).
/// Changing a role's rights = changing this file (reviewed and unit-tested), never a database row.
/// </summary>
public static class RolePermissions
{
    private static readonly IReadOnlyDictionary<StoreRole, IReadOnlySet<string>> Map =
        new Dictionary<StoreRole, IReadOnlySet<string>>
        {
            // The merchant who owns the shop: everything, including the subscription.
            [StoreRole.Owner] = Set(Permissions.All),

            // "Gestion complète de la boutique", except the subscription (Owner only).
            [StoreRole.Administrator] = Set(Permissions.All.Where(p => p != Permissions.SubscriptionManage)),

            // "Ajouter et modifier des produits" (+ categories and stock, part of the product module).
            [StoreRole.ProductManager] = Set(
            [
                Permissions.ProductsRead, Permissions.ProductsWrite,
                Permissions.CategoriesWrite, Permissions.InventoryManage,
                Permissions.SubscriptionRead,
            ]),

            // "Consulter commandes et changer statut" (+ comments and invoice, order actions of spec 4.5;
            // read-only customers for deliveries).
            [StoreRole.OrderManager] = Set(
            [
                Permissions.ProductsRead,
                Permissions.OrdersRead, Permissions.OrdersStatusUpdate,
                Permissions.OrdersComment, Permissions.OrdersInvoice,
                Permissions.CustomersRead,
                Permissions.SubscriptionRead,
            ]),

            // "Consulter clients et répondre aux messages" (contact form + order comments, decision D16).
            [StoreRole.CustomerService] = Set(
            [
                Permissions.ProductsRead,
                Permissions.CustomersRead, Permissions.CustomersManage, Permissions.MessagesReply,
                Permissions.OrdersRead, Permissions.OrdersComment,
                Permissions.ReviewsModerate,
                Permissions.SubscriptionRead,
            ]),
        };

    private static readonly IReadOnlySet<string> Empty = new HashSet<string>();

    /// <summary>Permissions granted to a role. An unknown role gets nothing (fail-closed).</summary>
    public static IReadOnlySet<string> For(StoreRole role) =>
        Map.TryGetValue(role, out var permissions) ? permissions : Empty;

    public static bool Has(StoreRole role, string permission) => For(role).Contains(permission);

    private static IReadOnlySet<string> Set(IEnumerable<string> permissions) =>
        new HashSet<string>(permissions, StringComparer.Ordinal);
}

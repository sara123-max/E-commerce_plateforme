/**
 * Permission codes sent by the API in the session (store.permissions). The UI only uses them to
 * show or hide buttons: the API checks the permission again on every request.
 */
export const Permissions = {
  ProductsRead: 'products.read',
  ProductsWrite: 'products.write',
  CategoriesWrite: 'categories.write',
  InventoryManage: 'inventory.manage',
  DeliveryManage: 'delivery.manage',
  OrdersRead: 'orders.read',
  OrdersStatusUpdate: 'orders.status.update',
  OrdersComment: 'orders.comment',
  /** Download the order's PDF receipt ("Bon de commande", D31). */
  OrdersInvoice: 'orders.invoice',
  CustomersRead: 'customers.read',
  /** Rename, block / unblock a customer, add internal notes (D33). */
  CustomersManage: 'customers.manage',
  /** Create, change and delete the shop's promo codes (D35). */
  CouponsManage: 'coupons.manage',
  /** KPIs and analytics, revenue included (D36). */
  DashboardView: 'dashboard.view',
  /** See the subscription state and limits — every role (D50). */
  SubscriptionRead: 'subscription.read',
  /** Request, renew or cancel the subscription — Owner only. */
  SubscriptionManage: 'subscription.manage',
  /** The shop's audit log (D49). */
  AuditRead: 'audit.read',
  /** The team: invitations, disabling and removing members (Owner, Administrator; D52). */
  MembersManage: 'members.manage',
  /** The shop's look, including the home page editor (Owner, Administrator; D55). */
  ThemesManage: 'themes.manage',
} as const

export type Permission = (typeof Permissions)[keyof typeof Permissions]

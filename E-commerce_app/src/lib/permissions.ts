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
} as const

export type Permission = (typeof Permissions)[keyof typeof Permissions]

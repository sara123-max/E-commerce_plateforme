import { useQuery } from '@tanstack/react-query'
import type { PagedResult } from '@/types/api'
import { storefrontClient } from '../api/client'
import { storefrontKeys } from '../api/catalogue-api'

/** Customer's orders (API: /storefront/checkout and /storefront/account/orders). Cash on delivery only (D8). */
export type OrderStatus =
  | 'Pending'
  | 'Confirmed'
  | 'Preparing'
  | 'Shipped'
  | 'Delivered'
  | 'Cancelled'
  | 'Returned'
export type PaymentStatus = 'Pending' | 'Paid' | 'Refunded' | 'Failed'

export interface OrderPlaced {
  number: number
  reference: string
  status: OrderStatus
  paymentMethod: 'CashOnDelivery'
  total: number
  placedAt: string
}

export interface CustomerOrderSummary {
  number: number
  reference: string
  placedAt: string
  status: OrderStatus
  total: number
  itemCount: number
}

export interface CustomerOrderItem {
  productId: number | null
  productName: string
  variantLabel: string | null
  unitPrice: number
  quantity: number
  lineTotal: number
  imageUrl: string | null
}

export interface CustomerOrder {
  number: number
  reference: string
  placedAt: string
  status: OrderStatus
  paymentMethod: 'CashOnDelivery'
  paymentStatus: PaymentStatus
  items: CustomerOrderItem[]
  subtotal: number
  discount: number
  deliveryFee: number
  total: number
  deliveryMethodName: string
  deliveryEstimatedDelay: string | null
  shippingAddress: {
    fullName: string
    phone: string
    street: string
    city: string
    governorate: string
    postalCode: string | null
  }
  note: string | null
  history: { status: OrderStatus; changedAt: string }[]
}

export interface PlaceOrderInput {
  idempotencyKey: string
  addressId: number
  deliveryMethodId: number
  note: string | null
  /** Promo code typed by the customer; the server checks it again and computes the discount (D35). */
  couponCode?: string | null
}

export type CouponType = 'Percentage' | 'FixedAmount'

/** What a promo code gives on the current cart (POST /storefront/checkout/coupon). */
export interface CouponPreview {
  /** The code as the shop stores it (capitals). */
  code: string
  type: CouponType
  /** Percent (Percentage) or TND (FixedAmount). */
  value: number
  subtotal: number
  discount: number
}

export const ordersApi = {
  place: (input: PlaceOrderInput) =>
    storefrontClient.post<OrderPlaced>('/storefront/checkout', input),
  checkCoupon: (code: string) =>
    storefrontClient.post<CouponPreview>('/storefront/checkout/coupon', {
      code,
    }),
  mine: (page: number) =>
    storefrontClient.get<PagedResult<CustomerOrderSummary>>(
      `/storefront/account/orders?page=${page}&pageSize=10`
    ),
  one: (number: number) =>
    storefrontClient.get<CustomerOrder>(`/storefront/account/orders/${number}`),
  /** The order's "Bon de commande" PDF (D31, not an invoice). */
  receipt: (number: number) =>
    storefrontClient.getFile(`/storefront/account/orders/${number}/receipt`),
}

export const ordersKeys = {
  all: () => [...storefrontKeys.all(), 'account', 'orders'] as const,
  list: (page: number) => [...ordersKeys.all(), 'list', page] as const,
  one: (number: number) => [...ordersKeys.all(), number] as const,
}

export function useMyOrders(page: number) {
  return useQuery({
    queryKey: ordersKeys.list(page),
    queryFn: () => ordersApi.mine(page),
    placeholderData: (previous) => previous,
  })
}

export function useMyOrder(number: number) {
  return useQuery({
    queryKey: ordersKeys.one(number),
    queryFn: () => ordersApi.one(number),
    enabled: Number.isInteger(number) && number > 0,
  })
}

export const ORDER_STATUS_LABELS: Record<OrderStatus, string> = {
  Pending: 'En attente de confirmation',
  Confirmed: 'Confirmée',
  Preparing: 'En préparation',
  Shipped: 'Expédiée',
  Delivered: 'Livrée',
  Cancelled: 'Annulée',
  Returned: 'Retournée',
}

export const PAYMENT_STATUS_LABELS: Record<PaymentStatus, string> = {
  Pending: 'À payer à la livraison',
  Paid: 'Payée',
  Refunded: 'Remboursée',
  Failed: 'Échouée',
}

/** The normal path of an order, in order. Cancelled and Returned leave it. */
export const ORDER_STEPS: OrderStatus[] = [
  'Pending',
  'Confirmed',
  'Preparing',
  'Shipped',
  'Delivered',
]

/** Short names for the tracking steps. */
export const ORDER_STEP_LABELS: Record<OrderStatus, string> = {
  Pending: 'Reçue',
  Confirmed: 'Confirmée',
  Preparing: 'En préparation',
  Shipped: 'Expédiée',
  Delivered: 'Livrée',
  Cancelled: 'Annulée',
  Returned: 'Retournée',
}

const dateFormatter = new Intl.DateTimeFormat('fr-FR', {
  day: 'numeric',
  month: 'long',
  year: 'numeric',
})
const dateTimeFormatter = new Intl.DateTimeFormat('fr-FR', {
  day: 'numeric',
  month: 'short',
  hour: '2-digit',
  minute: '2-digit',
})

/** "18 décembre 2026". */
export function formatOrderDate(iso: string): string {
  return dateFormatter.format(new Date(iso))
}

/** "18 déc., 10:00". */
export function formatOrderDateTime(iso: string): string {
  return dateTimeFormatter.format(new Date(iso))
}

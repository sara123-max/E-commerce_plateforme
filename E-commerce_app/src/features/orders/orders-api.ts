import {
  keepPreviousData,
  useMutation,
  useQuery,
  useQueryClient,
} from '@tanstack/react-query'
import { apiClient } from '@/lib/api-client'
import type { PagedResult } from '@/types/api'

/** Merchant order management (API /orders, Phase 5: D29 life cycle, D30 stock and payment). */
export type OrderStatus =
  | 'Pending'
  | 'Confirmed'
  | 'Preparing'
  | 'Shipped'
  | 'Delivered'
  | 'Cancelled'
  | 'Returned'
export type PaymentStatus = 'Pending' | 'Paid' | 'Refunded' | 'Failed'
export type PaymentMethod = 'CashOnDelivery'

export interface MerchantOrderListItem {
  number: number
  reference: string
  placedAt: string
  customerName: string
  shippingCity: string
  shippingGovernorate: string
  itemCount: number
  total: number
  paymentMethod: PaymentMethod
  paymentStatus: PaymentStatus
  status: OrderStatus
}

export interface OrderStatusCount {
  status: OrderStatus
  count: number
}

export interface MerchantOrderItem {
  productId: number | null
  variantId: number | null
  productName: string
  variantLabel: string | null
  sku: string
  unitPrice: number
  quantity: number
  lineTotal: number
  imageUrl: string | null
}

export interface MerchantOrderHistoryStep {
  fromStatus: OrderStatus | null
  toStatus: OrderStatus
  changedAt: string
  /** "Client", the staff member's name, or "Équipe". */
  changedBy: string
  note: string | null
}

export interface MerchantOrder {
  number: number
  reference: string
  placedAt: string
  status: OrderStatus
  /** The statuses the order can move to now (empty when final). */
  nextStatuses: OrderStatus[]
  paymentMethod: PaymentMethod
  paymentStatus: PaymentStatus
  paidAt: string | null
  customer: {
    id: number
    fullName: string
    email: string | null
    phone: string | null
    isBlocked: boolean
  }
  items: MerchantOrderItem[]
  subtotal: number
  discount: number
  /** The promo code used for the discount (D35), null when none. */
  couponCode: string | null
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
  customerNote: string | null
  stockDeductedAt: string | null
  stockRestoredAt: string | null
  history: MerchantOrderHistoryStep[]
  commentCount: number
}

export interface OrderStatusChanged {
  order: MerchantOrder
  /** Things the merchant should know (e.g. a deleted product that could not go back to stock). */
  notices: string[]
}

export interface OrderComment {
  id: number
  authorName: string
  isMine: boolean
  text: string
  createdAt: string
}

export interface OrderListParams {
  page?: number
  pageSize?: number
  search?: string
  status?: OrderStatus
  /** yyyy-MM-dd, days of the shop's time zone, both included. */
  from?: string
  to?: string
}

export interface ChangeStatusInput {
  /** The status the merchant saw: the API answers 409 if the order changed meanwhile. */
  from: OrderStatus
  to: OrderStatus
  note: string | null
  /** Returns only: put the units back in stock (default true). */
  restock: boolean | null
}

export function toQuery(params: object) {
  const query = new URLSearchParams()
  for (const [key, value] of Object.entries(params)) {
    if (value !== undefined && value !== null && value !== '') {
      query.set(key, String(value))
    }
  }
  const text = query.toString()
  return text ? `?${text}` : ''
}

export const ordersApi = {
  list: (params: OrderListParams) =>
    apiClient.get<PagedResult<MerchantOrderListItem>>(
      `/orders${toQuery(params)}`
    ),
  statusCounts: () =>
    apiClient.get<OrderStatusCount[]>('/orders/status-counts'),
  one: (number: number) => apiClient.get<MerchantOrder>(`/orders/${number}`),
  changeStatus: (number: number, input: ChangeStatusInput) =>
    apiClient.post<OrderStatusChanged>(`/orders/${number}/status`, input),
  comments: (number: number) =>
    apiClient.get<OrderComment[]>(`/orders/${number}/comments`),
  addComment: (number: number, text: string) =>
    apiClient.post<OrderComment>(`/orders/${number}/comments`, { text }),
  receipt: (number: number) => apiClient.getFile(`/orders/${number}/receipt`),
}

export const orderKeys = {
  all: ['orders'] as const,
  list: (params: OrderListParams) => ['orders', 'list', params] as const,
  counts: ['orders', 'counts'] as const,
  one: (number: number) => ['orders', 'one', number] as const,
  comments: (number: number) => ['orders', 'comments', number] as const,
}

export function useOrders(params: OrderListParams) {
  return useQuery({
    queryKey: orderKeys.list(params),
    queryFn: () => ordersApi.list(params),
    placeholderData: keepPreviousData,
  })
}

export function useOrderStatusCounts() {
  return useQuery({
    queryKey: orderKeys.counts,
    queryFn: ordersApi.statusCounts,
  })
}

export function useOrder(number: number) {
  return useQuery({
    queryKey: orderKeys.one(number),
    queryFn: () => ordersApi.one(number),
    enabled: Number.isInteger(number) && number > 0,
  })
}

/**
 * Changes the status. On success the page shows the order the API sent back; the lists, counts, stock and
 * customers are refreshed because confirming / cancelling moves stock and payment.
 */
export function useChangeOrderStatus(number: number) {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: (input: ChangeStatusInput) =>
      ordersApi.changeStatus(number, input),
    onSuccess: (result) => {
      queryClient.setQueryData(orderKeys.one(number), result.order)
      return Promise.all([
        queryClient.invalidateQueries({ queryKey: ['orders', 'list'] }),
        queryClient.invalidateQueries({ queryKey: orderKeys.counts }),
        queryClient.invalidateQueries({ queryKey: ['stock'] }),
        queryClient.invalidateQueries({ queryKey: ['products'] }),
        queryClient.invalidateQueries({ queryKey: ['customers'] }),
      ])
    },
  })
}

export function useOrderComments(number: number, enabled = true) {
  return useQuery({
    queryKey: orderKeys.comments(number),
    queryFn: () => ordersApi.comments(number),
    enabled: enabled && Number.isInteger(number) && number > 0,
  })
}

export function useAddOrderComment(number: number) {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: (text: string) => ordersApi.addComment(number, text),
    onSuccess: () =>
      Promise.all([
        queryClient.invalidateQueries({ queryKey: orderKeys.comments(number) }),
        queryClient.invalidateQueries({ queryKey: orderKeys.one(number) }),
      ]),
  })
}

/** The PDF file name the API gives (the browser cannot read the header across addresses). */
export const receiptFileName = (number: number) =>
  `bon-de-commande-${number}.pdf`

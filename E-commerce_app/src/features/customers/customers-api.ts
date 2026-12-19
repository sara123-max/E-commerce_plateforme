import {
  keepPreviousData,
  useMutation,
  useQuery,
  useQueryClient,
} from '@tanstack/react-query'
import { apiClient } from '@/lib/api-client'
import type { PagedResult } from '@/types/api'
import {
  toQuery,
  type OrderStatus,
  type PaymentStatus,
} from '../orders/orders-api'

/** The shop's customers, merchant side (API /customers, Phase 5, D33). */
export type CustomerStatusFilter = 'Active' | 'Blocked'
export type CustomerSort = 'Recent' | 'Name' | 'TotalSpent' | 'LastOrder'

export interface CustomerListItem {
  id: number
  fullName: string
  email: string | null
  phone: string | null
  isBlocked: boolean
  orderCount: number
  /** Sum of the customer's DELIVERED orders (cash on delivery: the paid ones). */
  totalSpent: number
  lastOrderAt: string | null
  registeredAt: string
}

export interface CustomerAddress {
  id: number
  label: string | null
  fullName: string
  phone: string
  street: string
  city: string
  governorate: string
  postalCode: string | null
  isDefault: boolean
}

export interface CustomerDetails {
  id: number
  fullName: string
  email: string | null
  phone: string | null
  isBlocked: boolean
  blockedReason: string | null
  registeredAt: string
  orderCount: number
  deliveredOrderCount: number
  totalSpent: number
  lastOrderAt: string | null
  addresses: CustomerAddress[]
  noteCount: number
}

export interface CustomerFileOrder {
  number: number
  reference: string
  placedAt: string
  itemCount: number
  total: number
  status: OrderStatus
  paymentStatus: PaymentStatus
}

export interface CustomerNote {
  id: number
  authorName: string
  isMine: boolean
  text: string
  createdAt: string
}

export interface CustomerListParams {
  page?: number
  pageSize?: number
  search?: string
  status?: CustomerStatusFilter
  sort?: CustomerSort
}

export const customersApi = {
  list: (params: CustomerListParams) =>
    apiClient.get<PagedResult<CustomerListItem>>(
      `/customers${toQuery(params)}`
    ),
  one: (id: number) => apiClient.get<CustomerDetails>(`/customers/${id}`),
  orders: (id: number, page: number) =>
    apiClient.get<PagedResult<CustomerFileOrder>>(
      `/customers/${id}/orders${toQuery({ page, pageSize: 10 })}`
    ),
  rename: (id: number, fullName: string) =>
    apiClient.put<CustomerDetails>(`/customers/${id}`, { fullName }),
  block: (id: number, reason: string) =>
    apiClient.post<CustomerDetails>(`/customers/${id}/block`, { reason }),
  unblock: (id: number) =>
    apiClient.post<CustomerDetails>(`/customers/${id}/unblock`),
  notes: (id: number) =>
    apiClient.get<CustomerNote[]>(`/customers/${id}/notes`),
  addNote: (id: number, text: string) =>
    apiClient.post<CustomerNote>(`/customers/${id}/notes`, { text }),
}

export const customerKeys = {
  all: ['customers'] as const,
  list: (params: CustomerListParams) => ['customers', 'list', params] as const,
  one: (id: number) => ['customers', 'one', id] as const,
  orders: (id: number, page: number) =>
    ['customers', 'orders', id, page] as const,
  notes: (id: number) => ['customers', 'notes', id] as const,
}

export function useCustomers(params: CustomerListParams) {
  return useQuery({
    queryKey: customerKeys.list(params),
    queryFn: () => customersApi.list(params),
    placeholderData: keepPreviousData,
  })
}

export function useCustomer(id: number) {
  return useQuery({
    queryKey: customerKeys.one(id),
    queryFn: () => customersApi.one(id),
    enabled: Number.isInteger(id) && id > 0,
  })
}

export function useCustomerOrders(id: number, page: number) {
  return useQuery({
    queryKey: customerKeys.orders(id, page),
    queryFn: () => customersApi.orders(id, page),
    placeholderData: keepPreviousData,
  })
}

export function useCustomerNotes(id: number) {
  return useQuery({
    queryKey: customerKeys.notes(id),
    queryFn: () => customersApi.notes(id),
  })
}

/** Rename, block, unblock: the file comes back from the API; the lists and orders are refreshed. */
export function useCustomerActions(id: number) {
  const queryClient = useQueryClient()
  const onSuccess = (customer: CustomerDetails) => {
    queryClient.setQueryData(customerKeys.one(id), customer)
    return Promise.all([
      queryClient.invalidateQueries({ queryKey: ['customers', 'list'] }),
      queryClient.invalidateQueries({ queryKey: ['orders'] }),
    ])
  }
  return {
    rename: useMutation({
      mutationFn: (fullName: string) => customersApi.rename(id, fullName),
      onSuccess,
    }),
    block: useMutation({
      mutationFn: (reason: string) => customersApi.block(id, reason),
      onSuccess,
    }),
    unblock: useMutation({
      mutationFn: () => customersApi.unblock(id),
      onSuccess,
    }),
  }
}

export function useAddCustomerNote(id: number) {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: (text: string) => customersApi.addNote(id, text),
    onSuccess: () =>
      Promise.all([
        queryClient.invalidateQueries({ queryKey: customerKeys.notes(id) }),
        queryClient.invalidateQueries({ queryKey: customerKeys.one(id) }),
      ]),
  })
}

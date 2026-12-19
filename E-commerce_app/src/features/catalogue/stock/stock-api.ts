import {
  keepPreviousData,
  useMutation,
  useQuery,
  useQueryClient,
} from '@tanstack/react-query'
import { apiClient } from '@/lib/api-client'
import type { PagedResult } from '@/types/api'
import { productKeys, type StockLevel } from '../products/products-api'

export type StockMovementType = 'In' | 'Out' | 'Adjustment'

/** One line of a product's stock history (mirrors StockMovementDto). Quantity is signed. */
export interface StockMovement {
  id: number
  created: string
  type: StockMovementType
  quantity: number
  stockAfter: number
  variantId: number | null
  variantLabel: string | null
  reason: string | null
  reference: string | null
  createdByName: string | null
}

/**
 * In / Out: number of units (always positive, the server applies the sign).
 * Adjustment: the stock that was counted.
 */
export interface StockMovementInput {
  type: StockMovementType
  quantity: number
  variantId: number | null
  reason: string | null
  reference: string | null
}

export interface StockAlert {
  productId: number
  productName: string
  variantId: number | null
  variantLabel: string | null
  sku: string
  stockQuantity: number
  lowStockThreshold: number
  level: StockLevel
}

export interface StockSummary {
  lowCount: number
  outOfStockCount: number
}

export interface MovementListParams {
  page?: number
  pageSize?: number
  variantId?: number
  type?: StockMovementType
}

export interface AlertListParams {
  page?: number
  pageSize?: number
  level?: 'Low' | 'OutOfStock'
}

function toQuery(params: object) {
  const query = new URLSearchParams()
  for (const [key, value] of Object.entries(params)) {
    if (value !== undefined && value !== '') query.set(key, String(value))
  }
  const text = query.toString()
  return text ? `?${text}` : ''
}

export const stockApi = {
  movements: (productId: number, params: MovementListParams) =>
    apiClient.get<PagedResult<StockMovement>>(
      `/products/${productId}/stock-movements${toQuery(params)}`
    ),
  record: (productId: number, input: StockMovementInput) =>
    apiClient.post<StockMovement>(
      `/products/${productId}/stock-movements`,
      input
    ),
  alerts: (params: AlertListParams) =>
    apiClient.get<PagedResult<StockAlert>>(`/stock/alerts${toQuery(params)}`),
  summary: () => apiClient.get<StockSummary>('/stock/summary'),
}

export const stockKeys = {
  all: ['stock'] as const,
  movements: (productId: number, params: MovementListParams) =>
    ['stock', 'movements', productId, params] as const,
  alerts: (params: AlertListParams) => ['stock', 'alerts', params] as const,
  summary: ['stock', 'summary'] as const,
}

export function useStockMovements(
  productId: number,
  params: MovementListParams
) {
  return useQuery({
    queryKey: stockKeys.movements(productId, params),
    queryFn: () => stockApi.movements(productId, params),
    placeholderData: keepPreviousData,
  })
}

export function useStockAlerts(params: AlertListParams) {
  return useQuery({
    queryKey: stockKeys.alerts(params),
    queryFn: () => stockApi.alerts(params),
    placeholderData: keepPreviousData,
  })
}

/** Counts for the sidebar badge and the Stock page. */
export function useStockSummary(enabled = true) {
  return useQuery({
    queryKey: stockKeys.summary,
    queryFn: stockApi.summary,
    enabled,
  })
}

/** After a movement: the product, the lists, the history and the alerts all change. */
export function useRecordStockMovement(productId: number) {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: (input: StockMovementInput) =>
      stockApi.record(productId, input),
    onSuccess: () =>
      Promise.all([
        queryClient.invalidateQueries({ queryKey: productKeys.all }),
        queryClient.invalidateQueries({ queryKey: stockKeys.all }),
      ]),
  })
}

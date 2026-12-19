import {
  keepPreviousData,
  useMutation,
  useQuery,
  useQueryClient,
} from '@tanstack/react-query'
import { apiClient } from '@/lib/api-client'
import type { PagedResult } from '@/types/api'
import { toQuery } from '../orders/orders-api'

/** The shop's promo codes, merchant side (API /coupons, Phase 5, D35). */
export type CouponType = 'Percentage' | 'FixedAmount'

/** Computed by the server for today (shop day). */
export type CouponState =
  'Active' | 'Scheduled' | 'Expired' | 'UsedUp' | 'Inactive'

export interface Coupon {
  id: number
  /** Stored in capitals ("ETE2026"). Unique in the shop. */
  code: string
  type: CouponType
  /** Percent (Percentage, up to 100) or TND (FixedAmount). */
  value: number
  /** First and last valid day ("2026-12-19"), both included; null = no limit. */
  startsOn: string | null
  endsOn: string | null
  /** null = unlimited. */
  maxUses: number | null
  usedCount: number
  isActive: boolean
  state: CouponState
}

export type CouponInput = Omit<Coupon, 'id' | 'usedCount' | 'state'>

export interface CouponListParams {
  page?: number
  pageSize?: number
  search?: string
}

export const couponsApi = {
  list: (params: CouponListParams) =>
    apiClient.get<PagedResult<Coupon>>(`/coupons${toQuery(params)}`),
  create: (input: CouponInput) => apiClient.post<Coupon>('/coupons', input),
  update: (id: number, input: CouponInput) =>
    apiClient.put<Coupon>(`/coupons/${id}`, input),
  remove: (id: number) => apiClient.delete<void>(`/coupons/${id}`),
}

export const couponKeys = {
  all: ['coupons'] as const,
  list: (params: CouponListParams) => [...couponKeys.all, params] as const,
}

export function useCoupons(params: CouponListParams) {
  return useQuery({
    queryKey: couponKeys.list(params),
    queryFn: () => couponsApi.list(params),
    placeholderData: keepPreviousData,
  })
}

/** Create, update and delete; each one reloads the list. */
export function useCouponMutations() {
  const queryClient = useQueryClient()
  const refresh = () =>
    queryClient.invalidateQueries({ queryKey: couponKeys.all })
  return {
    create: useMutation({
      mutationFn: couponsApi.create,
      onSuccess: refresh,
    }),
    update: useMutation({
      mutationFn: ({ id, input }: { id: number; input: CouponInput }) =>
        couponsApi.update(id, input),
      onSuccess: refresh,
    }),
    remove: useMutation({ mutationFn: couponsApi.remove, onSuccess: refresh }),
  }
}

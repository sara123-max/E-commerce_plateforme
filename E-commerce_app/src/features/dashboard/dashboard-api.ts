import { keepPreviousData, useQuery } from '@tanstack/react-query'
import { apiClient } from '@/lib/api-client'
import { toQuery } from '../orders/orders-api'

/** Merchant dashboard figures (API /dashboard, Phase 6, D36 + D51). Days are the shop's days ("2026-12-19"). */

export interface PeriodFigures {
  from: string
  to: string
  revenue: number
  orders: number
  productsSold: number
  newCustomers: number
  visits: number
}

/** Change against the previous period, in percent; null when the previous value was 0. */
export interface DashboardChanges {
  revenue: number | null
  orders: number | null
  productsSold: number | null
  newCustomers: number | null
  visits: number | null
}

export interface DashboardKpis extends PeriodFigures {
  /** All the shop's customer accounts (not only the period's). */
  customers: number
  previous: PeriodFigures
  changes: DashboardChanges
}

export type SalesGranularity = 'Day' | 'Week' | 'Month'

export interface SalesPoint {
  /** The day, or the first day of the month. */
  period: string
  /** Delivered orders' totals (D36). */
  revenue: number
  deliveredOrders: number
  productsSold: number
  /** Orders placed (cancelled excluded). */
  orders: number
}

export interface SalesChart {
  from: string
  to: string
  granularity: SalesGranularity
  points: SalesPoint[]
}

export interface TopProduct {
  productId: number | null
  name: string
  sku: string
  quantitySold: number
  revenue: number
  stillInCatalogue: boolean
}

/** Today against yesterday at the same time of day. */
export interface DashboardToday {
  day: string
  measuredAt: string
  visitorsNow: number
  liveWindowMinutes: number
  visits: number
  visitsYesterday: number
  orders: number
  ordersYesterday: number
  orderedAmount: number
  orderedAmountYesterday: number
}

export interface ViewedProduct {
  productId: number
  name: string
  sku: string
  price: number
  promoPrice: number | null
  status: 'Active' | 'Inactive'
  /** Unique views: one per visitor, product and day. */
  views: number
}

export interface MostViewedProducts {
  from: string
  to: string
  totalViews: number
  products: ViewedProduct[]
}

export interface LoyalCustomer {
  customerId: number
  fullName: string
  email: string | null
  phone: string | null
  city: string | null
  deliveredOrders: number
  totalSpent: number
  lastOrderAt: string
}

export interface DashboardPeriodParams {
  from: string
  to: string
}

export const dashboardApi = {
  kpis: (period: DashboardPeriodParams) =>
    apiClient.get<DashboardKpis>(`/dashboard/kpis${toQuery(period)}`),
  sales: (period: DashboardPeriodParams, granularity: SalesGranularity) =>
    apiClient.get<SalesChart>(
      `/dashboard/sales${toQuery({ ...period, granularity })}`
    ),
  topProducts: (period: DashboardPeriodParams, limit = 5) =>
    apiClient.get<TopProduct[]>(
      `/dashboard/top-products${toQuery({ ...period, limit })}`
    ),
  today: () => apiClient.get<DashboardToday>('/dashboard/today'),
  mostViewed: (period: DashboardPeriodParams, limit = 5) =>
    apiClient.get<MostViewedProducts>(
      `/dashboard/most-viewed-products${toQuery({ ...period, limit })}`
    ),
  loyalCustomers: (limit = 5) =>
    apiClient.get<LoyalCustomer[]>(
      `/dashboard/loyal-customers${toQuery({ limit })}`
    ),
}

const keys = {
  all: ['dashboard'] as const,
  kpis: (period: DashboardPeriodParams) =>
    ['dashboard', 'kpis', period] as const,
  sales: (period: DashboardPeriodParams, granularity: SalesGranularity) =>
    ['dashboard', 'sales', period, granularity] as const,
  topProducts: (period: DashboardPeriodParams) =>
    ['dashboard', 'top-products', period] as const,
  today: ['dashboard', 'today'] as const,
  mostViewed: (period: DashboardPeriodParams) =>
    ['dashboard', 'most-viewed', period] as const,
  loyal: ['dashboard', 'loyal-customers'] as const,
}

/** "Right now" figures, refreshed every 30 seconds while the page is open. */
export function useDashboardToday() {
  return useQuery({
    queryKey: keys.today,
    queryFn: dashboardApi.today,
    refetchInterval: 30_000,
  })
}

export function useDashboardKpis(period: DashboardPeriodParams) {
  return useQuery({
    queryKey: keys.kpis(period),
    queryFn: () => dashboardApi.kpis(period),
    placeholderData: keepPreviousData,
  })
}

export function useSalesChart(
  period: DashboardPeriodParams,
  granularity: SalesGranularity
) {
  return useQuery({
    queryKey: keys.sales(period, granularity),
    queryFn: () => dashboardApi.sales(period, granularity),
    placeholderData: keepPreviousData,
  })
}

export function useTopProducts(period: DashboardPeriodParams) {
  return useQuery({
    queryKey: keys.topProducts(period),
    queryFn: () => dashboardApi.topProducts(period),
    placeholderData: keepPreviousData,
  })
}

export function useMostViewedProducts(period: DashboardPeriodParams) {
  return useQuery({
    queryKey: keys.mostViewed(period),
    queryFn: () => dashboardApi.mostViewed(period),
    placeholderData: keepPreviousData,
  })
}

export function useLoyalCustomers() {
  return useQuery({
    queryKey: keys.loyal,
    queryFn: () => dashboardApi.loyalCustomers(),
  })
}

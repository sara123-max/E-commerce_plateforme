import {
  keepPreviousData,
  useMutation,
  useQuery,
  useQueryClient,
} from '@tanstack/react-query'
import { apiClient } from '@/lib/api-client'
import type { PagedResult } from '@/types/api'
import type { CurrentStore } from '@/features/auth/api/types'
import type { AuditLogEntry, AuditLogParams } from '@/features/audit/audit-api'
import type {
  BillingPeriod,
  Plan,
  Subscription,
  SubscriptionStatus,
} from '@/features/subscription/subscription-api'
import { toQuery } from '../orders/orders-api'

/** Super Admin API (/admin/*, Phase 6, D40–D50). The API re-checks the SuperAdmin role on every call. */

export type StoreStatus = 'Active' | 'Suspended' | 'Closed'
export type AdminSubscriptionState = 'Trial' | 'Active' | 'Expired'

export interface AdminStore {
  id: number
  name: string
  subdomain: string
  status: StoreStatus
  created: string
  subscriptionState: AdminSubscriptionState
  planId: number | null
  planName: string | null
  subscriptionEndsAt: string | null
  hasPendingRequest: boolean
}

export interface AdminStoreParams {
  page?: number
  pageSize?: number
  search?: string
  status?: StoreStatus
  subscriptionState?: AdminSubscriptionState
  hasPendingRequest?: boolean
}

export interface AdminStoreDetails {
  id: number
  name: string
  subdomain: string
  status: StoreStatus
  created: string
  contactEmail: string | null
  contactPhone: string | null
  owner: {
    userId: string
    fullName: string
    email: string | null
    phone: string | null
  } | null
  subscriptionState: AdminSubscriptionState
  current: Subscription | null
  next: Subscription | null
  pending: Subscription | null
  history: Subscription[]
  usage: {
    products: number
    maxProducts: number | null
    users: number
    maxUsers: number | null
    orders: number
    customers: number
  }
  suspension: {
    suspendedAt: string
    suspendedBy: string | null
    reason: string
  } | null
}

/** Support access (D19): a 15-minute token for the shop, with the Owner's permissions. */
export interface StoreAccess {
  accessToken: string
  accessTokenExpiresAt: string
  store: CurrentStore
}

export interface AdminSubscription {
  id: number
  storeId: number
  storeName: string
  storeSubdomain: string
  isTrial: boolean
  planId: number | null
  planName: string | null
  billingPeriod: BillingPeriod | null
  status: SubscriptionStatus
  trialEndsAt: string | null
  startsAt: string | null
  endsAt: string | null
  price: number | null
  amountPaid: number | null
  requestedAt: string | null
  confirmedAt: string | null
  cancellationRequestedAt: string | null
  endedAt: string | null
}

export interface AdminSubscriptionDetails {
  subscription: AdminSubscription
  maxProducts: number | null
  maxUsers: number | null
  requestedBy: string | null
  confirmedBy: string | null
  cancellationRequestedBy: string | null
  paymentNote: string | null
}

export interface AdminSubscriptionParams {
  page?: number
  pageSize?: number
  search?: string
  status?: Exclude<SubscriptionStatus, 'Suspended'>
  billingPeriod?: BillingPeriod
  cancellationRequested?: boolean
}

export interface AdminPlan {
  plan: Plan
  activeSubscriptions: number
  pendingRequests: number
  created: string
  lastModified: string
}

export interface PlanInput {
  name: string
  monthlyPrice: number
  yearlyPrice: number
  /** null = unlimited. */
  maxProducts: number | null
  maxUsers: number | null
  sortOrder: number
  isActive: boolean
}

export interface PlatformAuditParams extends AuditLogParams {
  storeId?: number
  platformOnly?: boolean
}

export interface ShopUsage {
  storeId: number
  name: string
  subdomain: string
  status: StoreStatus
  products: number
  orders: number
  customers: number
  members: number
  /** Size of the shop's images; null when the storage cannot be measured. */
  storageBytes: number | null
  requests: number
}

export interface Monitoring {
  measuredAt: string
  process: {
    cpuUsagePercent: number | null
    cpuSampleMilliseconds: number
    workingSetBytes: number
    managedMemoryBytes: number
    processorCount: number
    startedAt: string
  }
  databaseSizeBytes: number | null
  requests: { since: string; total: number; withoutShop: number }
  shops: PagedResult<ShopUsage>
  /** What this installation cannot measure (said, never estimated). */
  notMeasured: string[]
}

export type LogLevel = 'Warning' | 'Error' | 'Critical'

export interface SystemLog {
  id: number
  timestamp: string
  level: string
  category: string
  message: string
  exception: string | null
  storeId: number | null
  storeName: string | null
  requestPath: string | null
}

export interface SystemLogParams {
  page?: number
  pageSize?: number
  storeId?: number
  level?: LogLevel
  from?: string
  to?: string
  search?: string
}

export const adminApi = {
  stores: (params: AdminStoreParams) =>
    apiClient.get<PagedResult<AdminStore>>(`/admin/stores${toQuery(params)}`),
  store: (id: number) =>
    apiClient.get<AdminStoreDetails>(`/admin/stores/${id}`),
  suspend: (id: number, reason: string) =>
    apiClient.post<AdminStoreDetails>(`/admin/stores/${id}/suspend`, {
      reason,
    }),
  reactivate: (id: number) =>
    apiClient.post<AdminStoreDetails>(`/admin/stores/${id}/activate`),
  access: (id: number) =>
    apiClient.post<StoreAccess>(`/admin/stores/${id}/access`),
  subscriptions: (params: AdminSubscriptionParams) =>
    apiClient.get<PagedResult<AdminSubscription>>(
      `/admin/subscriptions${toQuery(params)}`
    ),
  pending: (params: { page?: number; pageSize?: number }) =>
    apiClient.get<PagedResult<AdminSubscription>>(
      `/admin/subscriptions/pending${toQuery(params)}`
    ),
  confirmPayment: (
    id: number,
    amountPaid: number | null,
    note: string | null
  ) =>
    apiClient.post<AdminSubscriptionDetails>(
      `/admin/subscriptions/${id}/confirm-payment`,
      { amountPaid, note }
    ),
  plans: () => apiClient.get<AdminPlan[]>('/admin/plans'),
  createPlan: (input: PlanInput) =>
    apiClient.post<AdminPlan>('/admin/plans', input),
  updatePlan: (id: number, input: PlanInput) =>
    apiClient.put<AdminPlan>(`/admin/plans/${id}`, input),
  setPlanActive: (id: number, isActive: boolean) =>
    apiClient.patch<AdminPlan>(`/admin/plans/${id}/status`, { isActive }),
  audit: (params: PlatformAuditParams) =>
    apiClient.get<PagedResult<AuditLogEntry>>(
      `/admin/audit-logs${toQuery(params)}`
    ),
  monitoring: (params: { page?: number; pageSize?: number; search?: string }) =>
    apiClient.get<Monitoring>(`/admin/monitoring${toQuery(params)}`),
  logs: (params: SystemLogParams) =>
    apiClient.get<PagedResult<SystemLog>>(`/admin/logs${toQuery(params)}`),
}

export const adminKeys = {
  all: ['admin'] as const,
  stores: (params: AdminStoreParams) => ['admin', 'stores', params] as const,
  store: (id: number) => ['admin', 'store', id] as const,
  subscriptions: (params: AdminSubscriptionParams) =>
    ['admin', 'subscriptions', params] as const,
  pending: (page: number) => ['admin', 'pending', page] as const,
  plans: ['admin', 'plans'] as const,
  audit: (params: PlatformAuditParams) => ['admin', 'audit', params] as const,
  monitoring: (params: object) => ['admin', 'monitoring', params] as const,
  logs: (params: SystemLogParams) => ['admin', 'logs', params] as const,
}

export function useAdminStores(params: AdminStoreParams) {
  return useQuery({
    queryKey: adminKeys.stores(params),
    queryFn: () => adminApi.stores(params),
    placeholderData: keepPreviousData,
  })
}

export function useAdminStore(id: number) {
  return useQuery({
    queryKey: adminKeys.store(id),
    queryFn: () => adminApi.store(id),
    enabled: Number.isInteger(id) && id > 0,
  })
}

export function useAdminSubscriptions(params: AdminSubscriptionParams) {
  return useQuery({
    queryKey: adminKeys.subscriptions(params),
    queryFn: () => adminApi.subscriptions(params),
    placeholderData: keepPreviousData,
  })
}

export function usePendingPayments(page: number) {
  return useQuery({
    queryKey: adminKeys.pending(page),
    queryFn: () => adminApi.pending({ page, pageSize: 20 }),
    placeholderData: keepPreviousData,
  })
}

export function useAdminPlans() {
  return useQuery({ queryKey: adminKeys.plans, queryFn: adminApi.plans })
}

export function usePlatformAudit(params: PlatformAuditParams) {
  return useQuery({
    queryKey: adminKeys.audit(params),
    queryFn: () => adminApi.audit(params),
    placeholderData: keepPreviousData,
  })
}

export function useMonitoring(params: {
  page?: number
  pageSize?: number
  search?: string
}) {
  return useQuery({
    queryKey: adminKeys.monitoring(params),
    queryFn: () => adminApi.monitoring(params),
    placeholderData: keepPreviousData,
  })
}

export function useSystemLogs(params: SystemLogParams) {
  return useQuery({
    queryKey: adminKeys.logs(params),
    queryFn: () => adminApi.logs(params),
    placeholderData: keepPreviousData,
  })
}

/** Every Super Admin change reloads the admin screens (and the platform's own lists). */
export function useAdminMutations() {
  const queryClient = useQueryClient()
  const refresh = () =>
    queryClient.invalidateQueries({ queryKey: adminKeys.all })
  return {
    suspend: useMutation({
      mutationFn: ({ id, reason }: { id: number; reason: string }) =>
        adminApi.suspend(id, reason),
      onSuccess: refresh,
    }),
    reactivate: useMutation({
      mutationFn: adminApi.reactivate,
      onSuccess: refresh,
    }),
    access: useMutation({ mutationFn: adminApi.access }),
    confirmPayment: useMutation({
      mutationFn: ({
        id,
        amountPaid,
        note,
      }: {
        id: number
        amountPaid: number | null
        note: string | null
      }) => adminApi.confirmPayment(id, amountPaid, note),
      onSuccess: refresh,
    }),
    createPlan: useMutation({
      mutationFn: adminApi.createPlan,
      onSuccess: refresh,
    }),
    updatePlan: useMutation({
      mutationFn: ({ id, input }: { id: number; input: PlanInput }) =>
        adminApi.updatePlan(id, input),
      onSuccess: refresh,
    }),
    setPlanActive: useMutation({
      mutationFn: ({ id, isActive }: { id: number; isActive: boolean }) =>
        adminApi.setPlanActive(id, isActive),
      onSuccess: refresh,
    }),
  }
}

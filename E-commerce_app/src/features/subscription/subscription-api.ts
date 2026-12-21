import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { apiClient } from '@/lib/api-client'

/** Subscription of the current shop (API /subscriptions and /plans, Phase 6, D41–D46). */
export type BillingPeriod = 'Monthly' | 'Yearly'

export type SubscriptionStatus =
  'Trial' | 'Pending' | 'Active' | 'Expired' | 'Cancelled' | 'Suspended'

/** Full = everything allowed; ReadOnly = trial / subscription over (D39). */
export type ShopAccess = 'Full' | 'ReadOnly' | 'Suspended'

/** A SaaS plan. Null limit = unlimited. */
export interface Plan {
  id: number
  name: string
  monthlyPrice: number
  yearlyPrice: number
  maxProducts: number | null
  maxUsers: number | null
  isActive: boolean
  sortOrder: number
}

/** One subscription row: the trial, a request or a paid period. Limits: those that apply while it runs. */
export interface Subscription {
  id: number
  isTrial: boolean
  planId: number | null
  planName: string | null
  billingPeriod: BillingPeriod | null
  status: SubscriptionStatus
  trialEndsAt: string | null
  startsAt: string | null
  endsAt: string | null
  /** Price of the period, copied when it was requested. */
  price: number | null
  maxProducts: number | null
  maxUsers: number | null
  requestedAt: string | null
  amountPaid: number | null
  confirmedAt: string | null
  cancellationRequestedAt: string | null
  endedAt: string | null
}

export interface SubscriptionUsage {
  products: number
  maxProducts: number | null
  users: number
  maxUsers: number | null
}

/**
 * The shop's state: `current` = running trial / period (null when over: read-only), `next` = a paid renewal that
 * starts later, `pending` = a request waiting for the payment to be confirmed. The flags drive the buttons.
 */
export interface CurrentSubscription {
  current: Subscription | null
  next: Subscription | null
  pending: Subscription | null
  access: ShopAccess
  usage: SubscriptionUsage
  canRequest: boolean
  canRenew: boolean
  canCancel: boolean
}

export const subscriptionApi = {
  plans: () => apiClient.get<Plan[]>('/plans'),
  current: () => apiClient.get<CurrentSubscription>('/subscriptions/current'),
  history: () => apiClient.get<Subscription[]>('/subscriptions/history'),
  request: (planId: number, billingPeriod: BillingPeriod) =>
    apiClient.post<CurrentSubscription>('/subscriptions', {
      planId,
      billingPeriod,
    }),
  renew: (billingPeriod?: BillingPeriod) =>
    apiClient.post<CurrentSubscription>('/subscriptions/renew', {
      billingPeriod: billingPeriod ?? null,
    }),
  cancel: () => apiClient.post<CurrentSubscription>('/subscriptions/cancel'),
  withdraw: () =>
    apiClient.delete<CurrentSubscription>('/subscriptions/pending'),
}

export const subscriptionKeys = {
  all: ['subscription'] as const,
  current: ['subscription', 'current'] as const,
  history: ['subscription', 'history'] as const,
  plans: ['plans'] as const,
}

/** The shop's subscription state. `enabled` = the member may read it (subscription.read). */
export function useCurrentSubscription(enabled = true) {
  return useQuery({
    queryKey: subscriptionKeys.current,
    queryFn: subscriptionApi.current,
    enabled,
    // A 403 "store_suspended" is an answer, not a network glitch: no retries.
    retry: false,
  })
}

export function useSubscriptionHistory() {
  return useQuery({
    queryKey: subscriptionKeys.history,
    queryFn: subscriptionApi.history,
  })
}

export function usePlans() {
  return useQuery({
    queryKey: subscriptionKeys.plans,
    queryFn: subscriptionApi.plans,
  })
}

/** Owner actions; each one reloads the state and the history. */
export function useSubscriptionMutations() {
  const queryClient = useQueryClient()
  const onSuccess = (state: CurrentSubscription) => {
    queryClient.setQueryData(subscriptionKeys.current, state)
    return queryClient.invalidateQueries({ queryKey: subscriptionKeys.all })
  }
  return {
    request: useMutation({
      mutationFn: ({
        planId,
        billingPeriod,
      }: {
        planId: number
        billingPeriod: BillingPeriod
      }) => subscriptionApi.request(planId, billingPeriod),
      onSuccess,
    }),
    renew: useMutation({
      mutationFn: (billingPeriod?: BillingPeriod) =>
        subscriptionApi.renew(billingPeriod),
      onSuccess,
    }),
    cancel: useMutation({ mutationFn: subscriptionApi.cancel, onSuccess }),
    withdraw: useMutation({ mutationFn: subscriptionApi.withdraw, onSuccess }),
  }
}

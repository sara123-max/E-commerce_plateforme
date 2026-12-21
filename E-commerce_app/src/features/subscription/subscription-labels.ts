import type { StatusTone } from '@/components/shared/StatusPill'
import { formatPrice } from '@/lib/money'
import type { BillingPeriod, Plan, Subscription } from './subscription-api'

export const billingPeriodLabels: Record<BillingPeriod, string> = {
  Monthly: 'Mensuel',
  Yearly: 'Annuel',
}

const perPeriod: Record<BillingPeriod, string> = {
  Monthly: '/ mois',
  Yearly: '/ an',
}

/** "Essai gratuit" or the plan's name. */
export function subscriptionName(subscription: Subscription) {
  return subscription.isTrial
    ? 'Essai gratuit'
    : (subscription.planName ?? 'Formule')
}

/** Status shown on a subscription row (a running period with a cancellation says so). */
export function subscriptionStatus(subscription: Subscription): {
  label: string
  tone: StatusTone
} {
  if (
    subscription.status === 'Active' &&
    subscription.cancellationRequestedAt
  ) {
    return { label: 'Résiliation demandée', tone: 'warning' }
  }
  switch (subscription.status) {
    case 'Trial':
      return { label: 'Essai', tone: 'info' }
    case 'Pending':
      return { label: 'En attente de paiement', tone: 'warning' }
    case 'Active':
      return { label: 'Active', tone: 'success' }
    case 'Expired':
      return { label: 'Expirée', tone: 'neutral' }
    case 'Cancelled':
      return { label: 'Résiliée', tone: 'neutral' }
    case 'Suspended':
      return { label: 'Suspendue', tone: 'danger' }
  }
}

/** End of the period the row covers (trial end for the trial). */
export function periodEnd(subscription: Subscription) {
  return subscription.isTrial ? subscription.trialEndsAt : subscription.endsAt
}

/** Whole days left before `end` (0 on the last day). */
export function daysLeft(end: string, now = new Date()) {
  return Math.max(
    0,
    Math.ceil((new Date(end).getTime() - now.getTime()) / 86_400_000)
  )
}

/** "110,000 DT / mois". */
export function formatPlanPrice(amount: number, period: BillingPeriod) {
  return `${formatPrice(amount)} ${perPeriod[period]}`
}

export function planPrice(plan: Plan, period: BillingPeriod) {
  return period === 'Monthly' ? plan.monthlyPrice : plan.yearlyPrice
}

/** "Jusqu'à 100 produits" / "Produits illimités". */
export function productLimitLabel(limit: number | null) {
  return limit === null
    ? 'Produits illimités'
    : `Jusqu'à ${limit.toLocaleString('fr-FR')} produits`
}

/** "2 utilisateurs" / "Utilisateurs illimités". */
export function userLimitLabel(limit: number | null) {
  return limit === null
    ? 'Utilisateurs illimités'
    : `${limit.toLocaleString('fr-FR')} utilisateur${limit > 1 ? 's' : ''}`
}

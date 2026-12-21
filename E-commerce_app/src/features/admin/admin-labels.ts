import type { StatusTone } from '@/components/shared/StatusPill'
import type { AdminSubscriptionState, StoreStatus } from './admin-api'

export const storeStatusLabels: Record<StoreStatus, string> = {
  Active: 'Active',
  Suspended: 'Suspendue',
  Closed: 'Fermée',
}

export const storeStatusTones: Record<StoreStatus, StatusTone> = {
  Active: 'success',
  Suspended: 'danger',
  Closed: 'neutral',
}

export const subscriptionStateLabels: Record<AdminSubscriptionState, string> = {
  Trial: 'Essai',
  Active: 'Abonnée',
  Expired: 'Expirée',
}

export const subscriptionStateTones: Record<
  AdminSubscriptionState,
  StatusTone
> = {
  Trial: 'info',
  Active: 'success',
  Expired: 'warning',
}

const sizeUnits = ['o', 'Ko', 'Mo', 'Go', 'To']

/** "12,4 Mo"; null → "Non mesuré". */
export function formatBytes(bytes: number | null) {
  if (bytes === null) return 'Non mesuré'
  let value = bytes
  let unit = 0
  while (value >= 1024 && unit < sizeUnits.length - 1) {
    value /= 1024
    unit++
  }
  return `${value.toLocaleString('fr-FR', { maximumFractionDigits: unit === 0 ? 0 : 1 })} ${sizeUnits[unit]}`
}

/** Compact filter controls (search, selects, dates), same style as the merchant lists. */
export const filterControlClass =
  'bg-muted/60 focus-visible:ring-ring/50 h-9 rounded-full border-0 px-3 text-sm outline-none focus-visible:ring-3'

export const thClass = 'px-4 py-3 font-semibold'

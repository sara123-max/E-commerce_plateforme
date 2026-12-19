import type { StatusTone } from '@/components/shared/StatusPill'
import type { StockMovementType } from './stock-api'

export const movementTypeLabels: Record<StockMovementType, string> = {
  In: 'Entrée',
  Out: 'Sortie',
  Adjustment: 'Inventaire',
}

export const movementTypeTones: Record<StockMovementType, StatusTone> = {
  In: 'success',
  Out: 'danger',
  Adjustment: 'neutral',
}

const dateFormatter = new Intl.DateTimeFormat('fr-FR', {
  dateStyle: 'short',
  timeStyle: 'short',
})

export function formatDateTime(iso: string) {
  return dateFormatter.format(new Date(iso))
}

/** "+20", "−3" (real minus sign), "0". */
export function signed(quantity: number) {
  if (quantity > 0) return `+${quantity}`
  if (quantity < 0) return `−${Math.abs(quantity)}`
  return '0'
}

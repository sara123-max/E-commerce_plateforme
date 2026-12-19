import type { StatusTone } from '@/components/shared/StatusPill'
import { formatPrice } from '@/lib/money'
import type { Coupon, CouponState, CouponType } from './coupons-api'

export const couponStateLabels: Record<CouponState, string> = {
  Active: 'Actif',
  Scheduled: 'Programmé',
  Expired: 'Expiré',
  UsedUp: 'Épuisé',
  Inactive: 'Désactivé',
}

export const couponStateTones: Record<CouponState, StatusTone> = {
  Active: 'success',
  Scheduled: 'info',
  Expired: 'neutral',
  UsedUp: 'warning',
  Inactive: 'neutral',
}

export const couponTypeLabels: Record<CouponType, string> = {
  Percentage: 'Pourcentage (%)',
  FixedAmount: 'Montant fixe (DT)',
}

/** "2026-12-19" → "19/12/2026" (a shop day: no time zone to apply). */
export function formatDay(day: string): string {
  const [year, month, date] = day.split('-')
  return `${date}/${month}/${year}`
}

/** "−15 %" or "−20,000 DT". */
export function formatCouponValue(coupon: Pick<Coupon, 'type' | 'value'>) {
  return coupon.type === 'Percentage'
    ? `−${coupon.value.toLocaleString('fr-FR')} %`
    : `−${formatPrice(coupon.value)}`
}

/** "Du 01/12/2026 au 31/12/2026", "Jusqu'au …", "À partir du …" or "Sans limite de date". */
export function formatValidity(coupon: Pick<Coupon, 'startsOn' | 'endsOn'>) {
  const { startsOn, endsOn } = coupon
  if (startsOn && endsOn)
    return `Du ${formatDay(startsOn)} au ${formatDay(endsOn)}`
  if (endsOn) return `Jusqu'au ${formatDay(endsOn)}`
  if (startsOn) return `À partir du ${formatDay(startsOn)}`
  return 'Sans limite de date'
}

/** "3 / 100" or "3" when unlimited. */
export function formatUses(coupon: Pick<Coupon, 'usedCount' | 'maxUses'>) {
  return coupon.maxUses === null
    ? String(coupon.usedCount)
    : `${coupon.usedCount} / ${coupon.maxUses}`
}

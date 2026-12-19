import type { CouponPreview } from '../orders/orders-api'

// The same rule as the server (Coupon.DiscountFor). It only shows the amount on the page:
// the server checks the code and computes the discount again when the order is placed.

/** The discount for this subtotal: a percentage rounded to the millime, never more than the subtotal. */
export function couponDiscount(
  coupon: Pick<CouponPreview, 'type' | 'value'>,
  subtotal: number
): number {
  const discount =
    coupon.type === 'Percentage'
      ? Math.round(((subtotal * coupon.value) / 100) * 1000) / 1000
      : coupon.value
  return Math.max(0, Math.min(discount, subtotal))
}

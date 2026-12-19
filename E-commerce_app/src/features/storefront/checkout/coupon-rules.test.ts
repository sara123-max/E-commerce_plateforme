import { describe, expect, it } from 'vitest'
import { couponDiscount } from './coupon-rules'

describe('couponDiscount', () => {
  it('takes a percentage of the subtotal, rounded to the millime', () => {
    expect(couponDiscount({ type: 'Percentage', value: 15 }, 100)).toBe(15)
    expect(couponDiscount({ type: 'Percentage', value: 10 }, 89.9)).toBe(8.99)
    expect(couponDiscount({ type: 'Percentage', value: 33.33 }, 33.333)).toBe(
      11.11
    )
  })

  it('never takes more than the subtotal', () => {
    expect(couponDiscount({ type: 'FixedAmount', value: 20 }, 15)).toBe(15)
    expect(couponDiscount({ type: 'FixedAmount', value: 20 }, 100)).toBe(20)
    expect(couponDiscount({ type: 'Percentage', value: 100 }, 50)).toBe(50)
  })
})

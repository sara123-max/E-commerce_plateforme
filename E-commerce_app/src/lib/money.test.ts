import { describe, expect, it } from 'vitest'
import { amountToText, formatPrice, parseAmount } from './money'

describe('money (dinars, 3 decimals)', () => {
  it('formats prices with the millimes', () => {
    expect(formatPrice(89.9).replace(/\s/g, ' ')).toBe('89,900 DT')
    expect(formatPrice(1250).replace(/\s/g, ' ')).toBe('1 250,000 DT')
  })

  it('reads amounts typed with a comma, a dot or spaces', () => {
    expect(parseAmount('89,9')).toBe(89.9)
    expect(parseAmount('89.900')).toBe(89.9)
    expect(parseAmount(' 1 250,5 ')).toBe(1250.5)
    expect(parseAmount('')).toBeNull()
  })

  it('refuses amounts that are not valid', () => {
    expect(parseAmount('12,3456')).toBeNaN() // 4 decimals
    expect(parseAmount('abc')).toBeNaN()
    expect(parseAmount('-5')).toBeNaN()
  })

  it('writes an amount back into a field', () => {
    expect(amountToText(89.9)).toBe('89,900')
    expect(amountToText(null)).toBe('')
  })
})

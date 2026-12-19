import { afterEach, beforeEach, describe, expect, it } from 'vitest'
import { setCurrentShop } from '../shop'
import { localCart, MAX_QUANTITY } from './local-cart'

beforeEach(() => {
  window.localStorage.clear()
  setCurrentShop('fashion')
})

afterEach(() => {
  setCurrentShop(null)
})

describe('localCart', () => {
  it('keeps only product, variant and quantity, one line per product and variant', () => {
    localCart.add(1, null, 2)
    localCart.add(1, null, 1)
    localCart.add(2, 5, 1)

    expect(localCart.lines()).toEqual([
      { productId: 1, variantId: null, quantity: 3 },
      { productId: 2, variantId: 5, quantity: 1 },
    ])
    expect(window.localStorage.getItem('tunishop.cart.fashion')).not.toContain(
      'price'
    )
  })

  it('has one cart per shop', () => {
    localCart.add(1, null, 1)
    setCurrentShop('deco')

    expect(localCart.lines()).toEqual([])
  })

  it('limits the quantity and ignores damaged data', () => {
    localCart.add(1, null, 500)
    expect(localCart.lines()[0].quantity).toBe(MAX_QUANTITY)

    window.localStorage.setItem(
      'tunishop.cart.fashion',
      JSON.stringify([
        { productId: 3, variantId: null, quantity: 2 },
        { productId: 'x', quantity: 1 },
        { productId: 4, variantId: null, quantity: -5 },
      ])
    )
    expect(localCart.lines()).toEqual([
      { productId: 3, variantId: null, quantity: 2 },
    ])

    window.localStorage.setItem('tunishop.cart.fashion', 'not json')
    expect(localCart.lines()).toEqual([])
  })

  it('changes and removes lines', () => {
    localCart.add(1, null, 1)
    localCart.add(2, 7, 1)

    localCart.setQuantity(2, 7, 4)
    localCart.remove(1, null)

    expect(localCart.lines()).toEqual([
      { productId: 2, variantId: 7, quantity: 4 },
    ])
    localCart.clear()
    expect(localCart.lines()).toEqual([])
  })
})

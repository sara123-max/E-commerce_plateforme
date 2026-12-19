import { storefrontClient } from '../api/client'
import type { LocalCartLine } from './local-cart'

/** Server cart of the signed-in customer (API: /api/v1/storefront/cart). Prices come from the server. */
export interface CartLine {
  id: number
  productId: number
  variantId: number | null
  name: string
  variantLabel: string | null
  imageUrl: string | null
  unitPrice: number
  quantity: number
  available: number
  lineTotal: number
  /** Why this line cannot be ordered as it is (null = OK). */
  problem: string | null
}

export interface Cart {
  lines: CartLine[]
  itemCount: number
  subtotal: number
  canCheckout: boolean
}

export interface CartMergeResult {
  cart: Cart
  notices: string[]
}

export const cartApi = {
  get: () => storefrontClient.get<Cart>('/storefront/cart'),
  add: (productId: number, variantId: number | null, quantity: number) =>
    storefrontClient.post<Cart>('/storefront/cart/items', {
      productId,
      variantId,
      quantity,
    }),
  update: (lineId: number, quantity: number) =>
    storefrontClient.put<Cart>(`/storefront/cart/items/${lineId}`, {
      quantity,
    }),
  remove: (lineId: number) =>
    storefrontClient.delete<Cart>(`/storefront/cart/items/${lineId}`),
  merge: (items: LocalCartLine[]) =>
    storefrontClient.post<CartMergeResult>('/storefront/cart/merge', { items }),
}

import type { PublicDeliveryMethod } from '../api/types'

// The same rules as the server (DeliveryMethod.Serves / FeeFor). They only choose what the page shows:
// the server checks the governorate and computes the fee again when the order is placed.

/** True when the method delivers to this governorate. */
export function deliversTo(
  method: PublicDeliveryMethod,
  governorate: string
): boolean {
  const wanted = governorate.trim().toLocaleLowerCase('fr')
  return method.governorates.some((g) => g.toLocaleLowerCase('fr') === wanted)
}

/** The fee for an order of this subtotal: 0 from the method's free delivery threshold up. */
export function deliveryFeeFor(
  method: PublicDeliveryMethod,
  subtotal: number
): number {
  return method.freeShippingThreshold !== null &&
    subtotal >= method.freeShippingThreshold
    ? 0
    : method.fee
}

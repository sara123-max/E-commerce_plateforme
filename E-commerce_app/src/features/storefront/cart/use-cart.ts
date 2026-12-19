import {
  useMutation,
  useQuery,
  useQueryClient,
  type QueryClient,
} from '@tanstack/react-query'
import { toast } from 'sonner'
import { storefrontKeys } from '../api/catalogue-api'
import { useCustomerSession } from '../customer/customer-session'
import { cartApi, type Cart } from './cart-api'
import { localCart, useLocalCart } from './local-cart'

export const cartKey = () => [...storefrontKeys.all(), 'cart'] as const

/** The signed-in customer's server cart (null query while signed out). */
export function useServerCart() {
  const session = useCustomerSession()
  return useQuery({
    queryKey: cartKey(),
    queryFn: cartApi.get,
    enabled: session.status === 'authenticated',
  })
}

/** Units in the cart (header badge): the server cart once signed in, the browser cart before. */
export function useCartCount(): number {
  const session = useCustomerSession()
  const local = useLocalCart()
  const server = useServerCart()

  return session.status === 'authenticated'
    ? (server.data?.itemCount ?? 0)
    : local.reduce((sum, line) => sum + line.quantity, 0)
}

export interface AddToCartInput {
  productId: number
  variantId: number | null
  quantity: number
  /** Units that can be ordered now (from the product page). */
  available: number
  name: string
}

/**
 * Adds to the cart: the customer's server cart when signed in (the server checks product, option and
 * stock), the browser cart before (D26; checked again by the server when moved to the account).
 */
export function useAddToCart() {
  const session = useCustomerSession()
  const lines = useLocalCart()
  const queryClient = useQueryClient()

  const serverAdd = useMutation({
    mutationFn: (input: AddToCartInput) =>
      cartApi.add(input.productId, input.variantId, input.quantity),
    onSuccess: (cart, input) => {
      queryClient.setQueryData(cartKey(), cart)
      toast.success(`« ${input.name} » a été ajouté au panier.`)
    },
    onError: (error) => toast.error(error.message),
  })

  const add = async (input: AddToCartInput): Promise<boolean> => {
    if (session.status === 'authenticated') {
      try {
        await serverAdd.mutateAsync(input)
        return true
      } catch {
        return false
      }
    }

    const already =
      lines.find(
        (line) =>
          line.productId === input.productId &&
          line.variantId === input.variantId
      )?.quantity ?? 0

    if (already + input.quantity > input.available) {
      toast.error(
        input.available <= already
          ? 'Vous avez déjà toute la quantité disponible dans votre panier.'
          : `Il ne reste que ${input.available} unité(s) en stock.`
      )
      return false
    }

    if (!localCart.add(input.productId, input.variantId, input.quantity)) {
      toast.error('Votre panier est plein (50 articles différents).')
      return false
    }

    toast.success(`« ${input.name} » a été ajouté au panier.`)
    return true
  }

  return { add, pending: serverAdd.isPending }
}

/**
 * Right after login or sign-up (D26): the browser cart is moved into the customer's server cart,
 * then emptied. Lines the server could not add as asked are explained.
 */
export async function moveBrowserCartToAccount(
  queryClient: QueryClient
): Promise<void> {
  const lines = localCart.lines()
  if (lines.length === 0) return

  try {
    const result = await cartApi.merge(lines)
    queryClient.setQueryData<Cart>(cartKey(), result.cart)
    localCart.clear()
    result.notices.forEach((notice) => toast.warning(notice))
  } catch {
    // Kept in the browser: the next login tries again.
    toast.error(
      'Votre panier n’a pas pu être ajouté à votre compte. Réessayez plus tard.'
    )
  }
}

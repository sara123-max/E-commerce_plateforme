import { useMutation, useQueries, useQueryClient } from '@tanstack/react-query'
import { toast } from 'sonner'
import { ApiError } from '@/lib/api-client'
import { storefrontCatalogueApi, storefrontKeys } from '../api/catalogue-api'
import type { PublicProduct } from '../api/types'
import { useCustomerSession } from '../customer/customer-session'
import { cartApi, type Cart } from './cart-api'
import { localCart, useLocalCart, type LocalCartLine } from './local-cart'
import { cartKey, useServerCart } from './use-cart'

/** One cart line as shown on the cart page, whatever the cart (browser or server). */
export interface CartViewLine {
  key: string
  productId: number
  variantId: number | null
  name: string
  variantLabel: string | null
  imageUrl: string | null
  unitPrice: number
  quantity: number
  available: number
  lineTotal: number
  problem: string | null
}

export interface CartView {
  status: 'loading' | 'error' | 'ready'
  error?: Error
  lines: CartViewLine[]
  itemCount: number
  /** Total of the lines that can be ordered (delivery not included). */
  subtotal: number
  canCheckout: boolean
  signedIn: boolean
  setQuantity: (line: CartViewLine, quantity: number) => void
  remove: (line: CartViewLine) => void
  busy: boolean
}

/** Same rules as the server cart (CartRules.ViewAsync), for a line of the browser cart. */
export function viewOfLocalLine(
  line: LocalCartLine,
  product: PublicProduct | null | undefined
): CartViewLine {
  const key = `${line.productId}:${line.variantId ?? ''}`
  if (!product) {
    return {
      key,
      productId: line.productId,
      variantId: line.variantId,
      name: 'Produit indisponible',
      variantLabel: null,
      imageUrl: null,
      unitPrice: 0,
      quantity: line.quantity,
      available: 0,
      lineTotal: 0,
      problem: 'Ce produit n’est plus disponible.',
    }
  }

  const variant =
    line.variantId === null
      ? null
      : product.variants.find((v) => v.id === line.variantId)
  const unitPrice = variant?.price ?? product.promoPrice ?? product.price
  const available = variant
    ? variant.available
    : line.variantId === null
      ? product.available
      : 0
  const problem =
    line.variantId !== null && !variant
      ? 'Cette option n’est plus disponible.'
      : line.variantId === null && product.variants.length > 0
        ? 'Choisissez une option pour ce produit.'
        : available <= 0
          ? 'Ce produit est en rupture de stock.'
          : line.quantity > available
            ? `Il ne reste que ${available} unité(s) en stock.`
            : null

  return {
    key,
    productId: product.id,
    variantId: line.variantId,
    name: product.name,
    variantLabel: variant?.label ?? null,
    imageUrl: product.images[0]?.thumbnailUrl ?? null,
    unitPrice,
    quantity: line.quantity,
    available,
    lineTotal: unitPrice * line.quantity,
    problem,
  }
}

function totals(lines: CartViewLine[]) {
  return {
    itemCount: lines.reduce((sum, l) => sum + l.quantity, 0),
    subtotal: lines
      .filter((l) => l.problem === null)
      .reduce((sum, l) => sum + l.lineTotal, 0),
    canCheckout: lines.length > 0 && lines.every((l) => l.problem === null),
  }
}

/**
 * The cart page's data: the server cart once signed in; before login, the browser cart (D26) with
 * prices and stock read from the public product pages — never stored in the browser.
 */
export function useCartView(): CartView {
  const session = useCustomerSession()
  const signedIn = session.status === 'authenticated'
  const queryClient = useQueryClient()

  // Server cart
  const server = useServerCart()
  const update = useMutation({
    mutationFn: ({ id, quantity }: { id: number; quantity: number }) =>
      cartApi.update(id, quantity),
    onSuccess: (cart) => queryClient.setQueryData<Cart>(cartKey(), cart),
    onError: (error) => {
      toast.error(error.message)
      void queryClient.invalidateQueries({ queryKey: cartKey() })
    },
  })
  const remove = useMutation({
    mutationFn: (id: number) => cartApi.remove(id),
    onSuccess: (cart) => queryClient.setQueryData<Cart>(cartKey(), cart),
    onError: (error) => toast.error(error.message),
  })

  // Browser cart
  const local = useLocalCart()
  const productIds = signedIn ? [] : [...new Set(local.map((l) => l.productId))]
  const products = useQueries({
    queries: productIds.map((id) => ({
      queryKey: storefrontKeys.product(id),
      queryFn: async () => {
        try {
          return await storefrontCatalogueApi.product(id)
        } catch (error) {
          // A product no longer on sale is shown as "unavailable", not as a page error.
          if (error instanceof ApiError && error.status === 404) return null
          throw error
        }
      },
    })),
  })

  if (signedIn) {
    const cart = server.data
    const lines: CartViewLine[] = (cart?.lines ?? []).map((l) => ({
      ...l,
      key: String(l.id),
    }))
    return {
      status: server.isPending ? 'loading' : server.isError ? 'error' : 'ready',
      error: server.error ?? undefined,
      lines,
      itemCount: cart?.itemCount ?? 0,
      subtotal: cart?.subtotal ?? 0,
      canCheckout: cart?.canCheckout ?? false,
      signedIn,
      setQuantity: (line, quantity) =>
        update.mutate({ id: Number(line.key), quantity }),
      remove: (line) => remove.mutate(Number(line.key)),
      busy: update.isPending || remove.isPending,
    }
  }

  const byId = new Map(productIds.map((id, i) => [id, products[i]]))
  const loading = products.some((p) => p.isPending)
  const failed = products.find((p) => p.isError)
  const lines = loading
    ? []
    : local.map((l) => viewOfLocalLine(l, byId.get(l.productId)?.data))

  return {
    status: loading ? 'loading' : failed ? 'error' : 'ready',
    error: failed?.error ?? undefined,
    lines,
    ...totals(lines),
    signedIn,
    setQuantity: (line, quantity) =>
      localCart.setQuantity(line.productId, line.variantId, quantity),
    remove: (line) => localCart.remove(line.productId, line.variantId),
    busy: false,
  }
}

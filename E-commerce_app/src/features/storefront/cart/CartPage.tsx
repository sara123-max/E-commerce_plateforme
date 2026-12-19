import { Link, useNavigate } from 'react-router'
import { useQuery } from '@tanstack/react-query'
import {
  AlertCircle,
  ArrowLeft,
  ArrowRight,
  Lock,
  ShoppingBag,
  Truck,
  X,
} from 'lucide-react'
import { Button } from '@/components/ui/button'
import { formatPrice } from '@/lib/money'
import { cn } from '@/lib/utils'
import { storefrontCatalogueApi, storefrontKeys } from '../api/catalogue-api'
import { ProductImage } from '../components/ProductImage'
import { QuantityStepper } from '../components/QuantityStepper'
import { shopContainer } from '../layout/shop-context'
import type { CustomerLoginState } from '../customer/guards'
import { MAX_QUANTITY } from './local-cart'
import { useCartView, type CartView, type CartViewLine } from './use-cart-view'

const plural = (n: number, word: string) => `${n} ${word}${n > 1 ? 's' : ''}`

/**
 * Cart page: one row per product (photo, name and option, unit price, quantity, line total,
 * remove), a sticky order summary on desktop and a bottom checkout bar on phones. Prices and stock
 * always come from the server; ordering needs an account (D26), so a visitor logs in first.
 */
export function CartPage() {
  const cart = useCartView()
  const navigate = useNavigate()

  const checkout = () => {
    if (cart.signedIn) {
      navigate('/checkout')
    } else {
      const state: CustomerLoginState = { from: '/checkout' }
      navigate('/login', { state })
    }
  }

  const hasLines = cart.status === 'ready' && cart.lines.length > 0

  return (
    <div
      className={cn(
        shopContainer,
        'py-8 md:py-12',
        hasLines && 'pb-32 lg:pb-12'
      )}
    >
      <header className="mb-8 flex flex-wrap items-center justify-between gap-3 border-b border-black/10 pb-6 md:mb-10">
        <div className="flex items-center gap-3">
          <ShoppingBag className="size-7 md:size-8" aria-hidden />
          <h1 className="text-3xl font-black tracking-tight uppercase md:text-4xl">
            Votre panier
          </h1>
          {hasLines ? (
            <span className="rounded-full bg-black/5 px-3 py-1 text-sm font-medium text-black/60">
              {plural(cart.itemCount, 'article')}
            </span>
          ) : null}
        </div>
        <Link
          to="/products"
          className="group hidden items-center gap-2 text-sm font-medium text-black/60 transition-colors hover:text-black sm:inline-flex"
        >
          <ArrowLeft
            className="size-4 transition-transform group-hover:-translate-x-0.5"
            aria-hidden
          />
          Continuer mes achats
        </Link>
      </header>

      {cart.status === 'loading' ? (
        <CartSkeleton />
      ) : cart.status === 'error' ? (
        <p role="alert" className="py-16 text-center text-black/60">
          {cart.error?.message ?? 'Le panier n’a pas pu être chargé.'}
        </p>
      ) : cart.lines.length === 0 ? (
        <EmptyCart />
      ) : (
        <div className="grid items-start gap-8 lg:grid-cols-[minmax(0,1fr)_360px] xl:grid-cols-[minmax(0,1fr)_400px] xl:gap-12">
          <section aria-label="Contenu du panier">
            {/* Column titles (desktop) */}
            <div className="hidden grid-cols-[96px_minmax(0,1fr)_128px_112px_40px] gap-x-5 border-b border-black/10 pb-3 text-xs font-medium tracking-wider text-black/50 uppercase md:grid">
              <span className="col-span-2">Produit</span>
              <span className="text-center">Quantité</span>
              <span className="text-right">Total</span>
              <span className="sr-only">Retirer</span>
            </div>
            <ul
              aria-label="Articles du panier"
              className="divide-y divide-black/10 border-b border-black/10"
            >
              {cart.lines.map((line) => (
                <CartLineRow
                  key={line.key}
                  line={line}
                  disabled={cart.busy}
                  onQuantity={(q) => cart.setQuantity(line, q)}
                  onRemove={() => cart.remove(line)}
                />
              ))}
            </ul>
            <Link
              to="/products"
              className="group mt-6 inline-flex items-center gap-2 text-sm font-medium text-black/60 transition-colors hover:text-black sm:hidden"
            >
              <ArrowLeft className="size-4" aria-hidden />
              Continuer mes achats
            </Link>
          </section>

          <OrderSummary cart={cart} onCheckout={checkout} />
        </div>
      )}

      {hasLines ? (
        <MobileCheckoutBar cart={cart} onCheckout={checkout} />
      ) : null}
    </div>
  )
}

function CartLineRow({
  line,
  disabled,
  onQuantity,
  onRemove,
}: {
  line: CartViewLine
  disabled: boolean
  onQuantity: (quantity: number) => void
  onRemove: () => void
}) {
  const name = line.variantLabel
    ? `${line.name} — ${line.variantLabel}`
    : line.name
  const orderable = line.available > 0 && line.unitPrice > 0

  return (
    <li className="relative grid grid-cols-[88px_minmax(0,1fr)] gap-x-4 gap-y-3 py-6 md:grid-cols-[96px_minmax(0,1fr)_128px_112px_40px] md:items-center md:gap-x-5">
      <Link
        to={`/products/${line.productId}`}
        className="row-span-2 block size-[88px] md:row-span-1 md:size-24"
        tabIndex={-1}
        aria-hidden
      >
        <ProductImage
          url={line.imageUrl}
          alt=""
          className="size-full rounded-xl"
        />
      </Link>

      <div className="min-w-0 pr-10 md:pr-0">
        <Link
          to={`/products/${line.productId}`}
          className="line-clamp-2 font-semibold underline-offset-4 hover:underline"
        >
          {line.name}
        </Link>
        {line.variantLabel ? (
          <p className="mt-1 text-sm text-black/60">{line.variantLabel}</p>
        ) : null}
        {orderable ? (
          <p className="mt-1 text-sm text-black/60 tabular-nums">
            {formatPrice(line.unitPrice)}
            <span className="sr-only"> l’unité</span>
          </p>
        ) : null}
        {line.problem ? (
          <p
            role="alert"
            className="mt-2 inline-flex items-start gap-1.5 rounded-md bg-[#FF3333]/8 px-2 py-1 text-xs font-medium text-[#C21F1F]"
          >
            <AlertCircle className="mt-px size-3.5 shrink-0" aria-hidden />
            {line.problem}
          </p>
        ) : null}
      </div>

      {/* Phone: quantity and total on one line under the information; desktop: their own columns. */}
      <div className="col-start-2 flex items-center justify-between gap-3 md:contents">
        <div className="md:flex md:justify-center">
          {orderable ? (
            <QuantityStepper
              value={line.quantity}
              onChange={onQuantity}
              // A quantity above the stock can still be lowered, never raised.
              max={Math.min(
                MAX_QUANTITY,
                Math.max(line.quantity, line.available)
              )}
              disabled={disabled}
              label={`Quantité de ${name}`}
              className="h-10 w-32 gap-2 border border-black/15 bg-white px-3 transition-colors hover:border-black/40"
            />
          ) : null}
        </div>
        <div className="md:text-right">
          <span
            className={cn(
              'font-bold tabular-nums',
              !orderable && 'text-black/30'
            )}
          >
            {orderable ? formatPrice(line.lineTotal) : '—'}
          </span>
        </div>
      </div>

      <div className="absolute top-5 right-0 md:static md:flex md:justify-end">
        <RemoveButton name={name} disabled={disabled} onRemove={onRemove} />
      </div>
    </li>
  )
}

function RemoveButton({
  name,
  disabled,
  onRemove,
  className,
}: {
  name: string
  disabled: boolean
  onRemove: () => void
  className?: string
}) {
  return (
    <button
      type="button"
      onClick={onRemove}
      disabled={disabled}
      aria-label={`Retirer ${name} du panier`}
      title="Retirer"
      className={cn(
        'inline-flex size-8 items-center justify-center rounded-full text-black/40 transition-colors hover:bg-black/5 hover:text-black disabled:opacity-40',
        className
      )}
    >
      <X className="size-4" aria-hidden />
    </button>
  )
}

function CheckoutButton({
  cart,
  onCheckout,
  className,
}: {
  cart: CartView
  onCheckout: () => void
  className?: string
}) {
  return (
    <Button
      type="button"
      onClick={onCheckout}
      disabled={!cart.canCheckout || cart.busy}
      className={cn(
        'group h-14 w-full rounded-full bg-black text-base font-semibold text-white transition-all hover:bg-black/85 active:scale-[0.99] disabled:bg-black/30',
        className
      )}
    >
      Commander
      <ArrowRight
        className="size-5 transition-transform group-hover:translate-x-1"
        aria-hidden
      />
    </Button>
  )
}

function OrderSummary({
  cart,
  onCheckout,
}: {
  cart: CartView
  onCheckout: () => void
}) {
  return (
    <aside className="space-y-4 lg:sticky lg:top-28">
      <section
        aria-labelledby="cart-summary"
        className="rounded-2xl bg-[#F5F5F5] p-6 md:p-7"
      >
        <h2 id="cart-summary" className="text-lg font-bold">
          Récapitulatif
        </h2>

        <dl className="mt-6 space-y-4 text-sm">
          <div className="flex justify-between gap-4">
            <dt className="text-black/60">Articles ({cart.itemCount})</dt>
            <dd className="font-medium tabular-nums">
              {formatPrice(cart.subtotal)}
            </dd>
          </div>
          <div className="flex justify-between gap-4">
            <dt className="text-black/60">Livraison</dt>
            <dd className="text-right text-black/60">
              Calculée à l’étape suivante
            </dd>
          </div>
          <div className="flex items-baseline justify-between gap-4 border-t border-black/10 pt-5">
            <dt className="text-base font-bold">Total estimé</dt>
            <dd className="text-2xl font-black tabular-nums">
              {formatPrice(cart.subtotal)}
            </dd>
          </div>
        </dl>

        {!cart.canCheckout ? (
          <p
            role="alert"
            className="mt-5 flex gap-2 rounded-xl bg-white p-3 text-sm text-[#C21F1F]"
          >
            <AlertCircle className="mt-0.5 size-4 shrink-0" aria-hidden />
            Corrigez les articles signalés avant de commander.
          </p>
        ) : null}

        <CheckoutButton cart={cart} onCheckout={onCheckout} className="mt-6" />

        <p className="mt-4 flex items-center justify-center gap-2 text-xs text-black/60">
          <Lock className="size-3.5" aria-hidden />
          {cart.signedIn
            ? 'Vous ne payez qu’à la réception de votre commande.'
            : 'Connexion requise pour commander · paiement à la livraison'}
        </p>
      </section>

      <DeliveryInfo />
    </aside>
  )
}

/** Delivery options of the shop (from its settings), shown to reassure before checkout. */
function DeliveryInfo() {
  const methods = useQuery({
    queryKey: storefrontKeys.deliveryMethods(),
    queryFn: storefrontCatalogueApi.deliveryMethods,
  })
  if (!methods.data || methods.data.length === 0) return null

  const cheapest = Math.min(...methods.data.map((m) => m.fee))
  const thresholds = methods.data
    .map((m) => m.freeShippingThreshold)
    .filter((t): t is number => t !== null)
  const freeFrom = thresholds.length > 0 ? Math.min(...thresholds) : null
  return (
    <section
      aria-label="Livraison"
      className="flex gap-3 rounded-2xl border border-black/10 p-5 text-sm"
    >
      <Truck className="mt-0.5 size-5 shrink-0" aria-hidden />
      <div>
        <p className="font-semibold">
          {cheapest === 0
            ? 'Livraison gratuite disponible'
            : `Livraison à partir de ${formatPrice(cheapest)}`}
        </p>
        {cheapest > 0 && freeFrom !== null ? (
          <p className="mt-1 font-medium text-[#00866F]">
            Offerte dès {formatPrice(freeFrom)} d’achats
          </p>
        ) : null}
        <p className="mt-1 text-black/60">
          {methods.data
            .map((m) =>
              m.estimatedDelay ? `${m.name} (${m.estimatedDelay})` : m.name
            )
            .join(' · ')}
        </p>
      </div>
    </section>
  )
}

/** Phones: the total and the checkout button stay at the bottom of the screen. */
function MobileCheckoutBar({
  cart,
  onCheckout,
}: {
  cart: CartView
  onCheckout: () => void
}) {
  return (
    <div className="fixed inset-x-0 bottom-0 z-30 border-t border-black/10 bg-white/95 px-4 py-3 backdrop-blur lg:hidden">
      <div className="mx-auto flex max-w-xl items-center gap-4">
        <div className="shrink-0">
          <p className="text-xs text-black/60">Total estimé</p>
          <p className="text-lg font-black tabular-nums">
            {formatPrice(cart.subtotal)}
          </p>
        </div>
        <CheckoutButton
          cart={cart}
          onCheckout={onCheckout}
          className="h-12 w-auto min-w-0 flex-1"
        />
      </div>
    </div>
  )
}

function EmptyCart() {
  return (
    <div className="flex flex-col items-center py-16 text-center">
      <span className="flex size-20 items-center justify-center rounded-full bg-[#F5F5F5]">
        <ShoppingBag className="size-9 text-black/40" aria-hidden />
      </span>
      <p className="mt-6 text-xl font-bold">Votre panier est vide.</p>
      <p className="mt-2 max-w-sm text-black/60">
        Parcourez la boutique et ajoutez les produits qui vous plaisent.
      </p>
      <Button
        asChild
        className="mt-8 h-12 rounded-full bg-black px-10 text-base text-white hover:bg-black/85"
      >
        <Link to="/products">Découvrir la boutique</Link>
      </Button>
    </div>
  )
}

function CartSkeleton() {
  return (
    <div
      role="status"
      aria-label="Chargement du panier"
      className="grid gap-8 lg:grid-cols-[minmax(0,1fr)_360px]"
    >
      <div className="divide-y divide-black/10">
        {[0, 1, 2].map((i) => (
          <div key={i} className="flex animate-pulse gap-4 py-6">
            <div className="size-24 rounded-xl bg-black/5" />
            <div className="flex-1 space-y-3 pt-1">
              <div className="h-4 w-1/2 rounded bg-black/5" />
              <div className="h-3 w-1/4 rounded bg-black/5" />
            </div>
          </div>
        ))}
      </div>
      <div className="h-72 animate-pulse rounded-2xl bg-black/5" />
    </div>
  )
}

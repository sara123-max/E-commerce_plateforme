import { useState, type ReactNode } from 'react'
import { Link, useParams } from 'react-router'
import {
  ArrowLeft,
  Banknote,
  Check,
  Download,
  Loader2,
  MapPin,
  Truck,
} from 'lucide-react'
import { ApiError } from '@/lib/api-client'
import { saveFile } from '@/lib/download'
import { formatPrice } from '@/lib/money'
import { cn } from '@/lib/utils'
import { ProductImage } from '../components/ProductImage'
import { OrderStatusBadge } from '../orders/OrderStatusBadge'
import {
  ORDER_STEPS,
  ORDER_STEP_LABELS,
  PAYMENT_STATUS_LABELS,
  formatOrderDate,
  formatOrderDateTime,
  ordersApi,
  useMyOrder,
  type CustomerOrder,
} from '../orders/orders-api'

/** One order of the customer (US-046): tracking, items, amounts, delivery and payment. */
export function OrderDetailPage() {
  const number = Number(useParams().number)
  const order = useMyOrder(number)

  const back = (
    <Link
      to="/account/orders"
      className="mb-4 inline-flex items-center gap-1.5 text-sm text-black/60 hover:text-black"
    >
      <ArrowLeft className="size-4" aria-hidden />
      Mes commandes
    </Link>
  )

  if (!Number.isInteger(number) || number <= 0 || order.isError) {
    const notFound =
      !order.isError ||
      (order.error instanceof ApiError && order.error.status === 404)
    return (
      <section>
        {back}
        <p role="alert" className="text-black/60">
          {notFound
            ? 'Cette commande n’existe pas dans votre compte.'
            : order.error.message}
        </p>
      </section>
    )
  }

  if (order.isPending) {
    return (
      <p role="status" className="flex items-center gap-2 py-12 text-black/60">
        <Loader2 className="size-5 animate-spin" aria-hidden />
        Chargement de la commande…
      </p>
    )
  }

  const o = order.data
  return (
    <section aria-labelledby="order-title">
      {back}
      <div className="mb-6 flex flex-wrap items-center justify-between gap-3">
        <div>
          <h2 id="order-title" className="text-2xl font-bold">
            Commande {o.reference}
          </h2>
          <p className="text-sm text-black/60">
            Passée le {formatOrderDate(o.placedAt)}
          </p>
        </div>
        <div className="flex flex-wrap items-center gap-2">
          <OrderStatusBadge status={o.status} className="text-sm" />
          <ReceiptButton number={o.number} />
        </div>
      </div>

      <div className="space-y-5">
        <Tracking order={o} />

        <div className="grid gap-5 md:grid-cols-2">
          <InfoCard icon={Truck} title="Livraison">
            <p className="font-medium">{o.deliveryMethodName}</p>
            {o.deliveryEstimatedDelay ? (
              <p className="text-black/60">
                Délai estimé : {o.deliveryEstimatedDelay}
              </p>
            ) : null}
          </InfoCard>
          <InfoCard icon={MapPin} title="Adresse de livraison">
            <p className="font-medium">{o.shippingAddress.fullName}</p>
            <p className="text-black/60">
              {o.shippingAddress.street},{' '}
              {o.shippingAddress.postalCode
                ? `${o.shippingAddress.postalCode} `
                : ''}
              {o.shippingAddress.city} ({o.shippingAddress.governorate})
            </p>
            <p className="text-black/60">{o.shippingAddress.phone}</p>
          </InfoCard>
        </div>

        <section
          aria-labelledby="order-items"
          className="rounded-2xl border border-black/10 p-5 md:p-6"
        >
          <h3 id="order-items" className="mb-4 font-bold">
            Articles
          </h3>
          <ul className="divide-y divide-black/10">
            {o.items.map((item, index) => (
              <li
                key={`${item.productId ?? 'x'}-${index}`}
                className="flex items-center gap-4 py-3 first:pt-0 last:pb-0"
              >
                <ProductImage
                  url={item.imageUrl}
                  alt=""
                  className="size-16 shrink-0 rounded-xl"
                />
                <span className="min-w-0 flex-1 text-sm">
                  {item.productId ? (
                    <Link
                      to={`/products/${item.productId}`}
                      className="block truncate font-medium hover:underline"
                    >
                      {item.productName}
                    </Link>
                  ) : (
                    <span className="block truncate font-medium">
                      {item.productName}
                    </span>
                  )}
                  <span className="text-black/60">
                    {item.variantLabel ? `${item.variantLabel} · ` : ''}
                    {formatPrice(item.unitPrice)} × {item.quantity}
                  </span>
                </span>
                <span className="text-sm font-bold tabular-nums">
                  {formatPrice(item.lineTotal)}
                </span>
              </li>
            ))}
          </ul>

          <dl className="mt-5 space-y-2 border-t border-black/10 pt-4 text-sm">
            <div className="flex justify-between text-black/60">
              <dt>Sous-total</dt>
              <dd className="text-black tabular-nums">
                {formatPrice(o.subtotal)}
              </dd>
            </div>
            {o.discount > 0 ? (
              <div className="flex justify-between text-black/60">
                <dt>Réduction</dt>
                <dd className="text-[#B42318] tabular-nums">
                  −{formatPrice(o.discount)}
                </dd>
              </div>
            ) : null}
            <div className="flex justify-between text-black/60">
              <dt>Livraison</dt>
              <dd className="text-black tabular-nums">
                {o.deliveryFee === 0 ? 'Gratuite' : formatPrice(o.deliveryFee)}
              </dd>
            </div>
            <div className="flex justify-between border-t border-black/10 pt-3">
              <dt className="font-bold">Total</dt>
              <dd className="text-lg font-bold tabular-nums">
                {formatPrice(o.total)}
              </dd>
            </div>
          </dl>
        </section>

        <InfoCard icon={Banknote} title="Paiement">
          <p className="font-medium">Paiement à la livraison</p>
          <p className="text-black/60">
            {PAYMENT_STATUS_LABELS[o.paymentStatus]}
            {o.paymentStatus === 'Pending'
              ? ` · ${formatPrice(o.total)} en espèces`
              : ''}
          </p>
        </InfoCard>

        {o.note ? (
          <InfoCard title="Votre message à la boutique">
            <p className="whitespace-pre-line text-black/70">{o.note}</p>
          </InfoCard>
        ) : null}
      </div>
    </section>
  )
}

/**
 * Where the order is: the 5 normal steps with the date each was reached. A cancelled or returned order
 * shows its history instead (it left the normal path).
 */
function Tracking({ order }: { order: CustomerOrder }) {
  const reachedAt = new Map(
    order.history.map((step) => [step.status, step.changedAt])
  )

  if (order.status === 'Cancelled' || order.status === 'Returned') {
    return (
      <section
        aria-labelledby="order-tracking"
        className="rounded-2xl border border-black/10 p-5 md:p-6"
      >
        <h3 id="order-tracking" className="mb-4 font-bold">
          Suivi
        </h3>
        <ol className="space-y-3 text-sm">
          {order.history.map((step) => (
            <li key={`${step.status}-${step.changedAt}`} className="flex gap-3">
              <span className="font-medium">
                {ORDER_STEP_LABELS[step.status]}
              </span>
              <span className="text-black/60">
                {formatOrderDateTime(step.changedAt)}
              </span>
            </li>
          ))}
        </ol>
      </section>
    )
  }

  const currentIndex = ORDER_STEPS.indexOf(order.status)
  return (
    <section
      aria-labelledby="order-tracking"
      className="rounded-2xl border border-black/10 p-5 md:p-6"
    >
      <h3 id="order-tracking" className="mb-5 font-bold">
        Suivi
      </h3>
      <ol className="grid gap-4 sm:grid-cols-5 sm:gap-2">
        {ORDER_STEPS.map((status, index) => {
          const done = index <= currentIndex
          const current = index === currentIndex
          const date = reachedAt.get(status)
          return (
            <li
              key={status}
              aria-current={current ? 'step' : undefined}
              className="relative flex items-center gap-3 sm:flex-col sm:items-center sm:gap-2 sm:text-center"
            >
              {index > 0 ? (
                <span
                  aria-hidden
                  className={cn(
                    'absolute top-4 right-1/2 hidden h-0.5 w-full sm:block',
                    done ? 'bg-black' : 'bg-black/10'
                  )}
                />
              ) : null}
              <span
                className={cn(
                  'relative z-10 flex size-8 shrink-0 items-center justify-center rounded-full border-2 text-xs font-bold',
                  done
                    ? 'border-black bg-black text-white'
                    : 'border-black/15 bg-white text-black/40'
                )}
              >
                {done ? <Check className="size-4" aria-hidden /> : index + 1}
              </span>
              <span className="text-sm">
                <span
                  className={cn('block font-medium', !done && 'text-black/40')}
                >
                  {ORDER_STEP_LABELS[status]}
                  <span className="sr-only">
                    {done ? ' (fait)' : ' (à venir)'}
                  </span>
                </span>
                {date && done ? (
                  <span className="block text-xs text-black/60">
                    {formatOrderDateTime(date)}
                  </span>
                ) : null}
              </span>
            </li>
          )
        })}
      </ol>
      {order.status === 'Pending' ? (
        <p className="mt-5 rounded-xl bg-[#F0F0F0] p-3 text-sm text-black/70">
          La boutique va confirmer votre commande et vous contacter pour la
          livraison.
        </p>
      ) : null}
    </section>
  )
}

function InfoCard({
  icon: Icon,
  title,
  children,
}: {
  icon?: typeof Truck
  title: string
  children: ReactNode
}) {
  return (
    <section className="rounded-2xl border border-black/10 p-5 text-sm md:p-6">
      <h3 className="mb-2 flex items-center gap-2 font-bold">
        {Icon ? <Icon className="size-4" aria-hidden /> : null}
        {title}
      </h3>
      {children}
    </section>
  )
}

/** Downloads the order's "Bon de commande" (PDF). It is a summary of the order, not an invoice. */
function ReceiptButton({ number }: { number: number }) {
  const [pending, setPending] = useState(false)
  const [error, setError] = useState<string | null>(null)

  async function download() {
    setPending(true)
    setError(null)
    try {
      saveFile(await ordersApi.receipt(number), `bon-de-commande-${number}.pdf`)
    } catch (caught) {
      setError(
        caught instanceof Error ? caught.message : 'Téléchargement impossible.'
      )
    } finally {
      setPending(false)
    }
  }

  return (
    <span className="inline-flex flex-col items-end gap-1">
      <button
        type="button"
        onClick={download}
        disabled={pending}
        aria-busy={pending || undefined}
        className="inline-flex h-9 items-center gap-2 rounded-full border border-black/15 px-4 text-sm font-medium hover:bg-black/5 focus-visible:ring-2 focus-visible:ring-black/40 focus-visible:outline-none disabled:opacity-50"
      >
        {pending ? (
          <Loader2 className="size-4 animate-spin" aria-hidden />
        ) : (
          <Download className="size-4" aria-hidden />
        )}
        Bon de commande (PDF)
      </button>
      {error ? (
        <span role="alert" className="text-xs text-[#B42318]">
          {error}
        </span>
      ) : null}
    </span>
  )
}

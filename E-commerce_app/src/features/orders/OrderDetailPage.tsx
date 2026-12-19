import { useState, type ReactNode } from 'react'
import { Link, useParams } from 'react-router'
import {
  ArrowLeft,
  Banknote,
  Download,
  Loader2,
  MapPin,
  MessageSquare,
  Package,
  User,
} from 'lucide-react'
import { toast } from 'sonner'
import { Button } from '@/components/ui/button'
import { FormAlert } from '@/components/shared/FormAlert'
import { StatusPill } from '@/components/shared/StatusPill'
import { useCan } from '@/features/auth/session/use-can'
import { ApiError } from '@/lib/api-client'
import { saveFile } from '@/lib/download'
import { mediaUrl } from '@/lib/media'
import { formatPrice } from '@/lib/money'
import { Permissions } from '@/lib/permissions'
import { cn } from '@/lib/utils'
import {
  formatDateTime,
  orderStatusColors,
  orderStatusLabels,
  paymentStatusLabels,
  paymentStatusTones,
  statusActionLabels,
} from './order-labels'
import {
  ordersApi,
  receiptFileName,
  useOrder,
  type MerchantOrder,
  type OrderStatus,
} from './orders-api'
import { OrderStatusDialog } from './OrderStatusDialog'
import { OrderComments } from './OrderComments'
import { orderStatusIcons } from './order-icons'
import { OrderProgress } from './OrderProgress'

/** One order, merchant side (US-021..023): status actions, items, customer, delivery, payment, history, comments. */
export function OrderDetailPage() {
  const number = Number(useParams().number)
  const order = useOrder(number)

  const back = (
    <Link
      to="/dashboard/orders"
      className="text-muted-foreground hover:text-foreground mb-4 inline-flex items-center gap-1.5 text-sm"
    >
      <ArrowLeft className="size-4" aria-hidden />
      Commandes
    </Link>
  )

  if (!Number.isInteger(number) || number <= 0 || order.isError) {
    const notFound =
      !order.isError ||
      (order.error instanceof ApiError && order.error.status === 404)
    return (
      <section>
        {back}
        <FormAlert>
          {notFound
            ? "Cette commande n'existe pas dans votre boutique."
            : order.error.message}
        </FormAlert>
      </section>
    )
  }

  if (order.isPending) {
    return (
      <p
        role="status"
        className="text-muted-foreground flex items-center gap-2 py-16 text-sm"
      >
        <Loader2 className="size-4 animate-spin" aria-hidden />
        Chargement de la commande…
      </p>
    )
  }

  return (
    <section aria-labelledby="order-title">
      {back}
      <OrderView order={order.data} />
    </section>
  )
}

function OrderView({ order }: { order: MerchantOrder }) {
  const canUpdate = useCan(Permissions.OrdersStatusUpdate)
  const canComment = useCan(Permissions.OrdersComment)
  const canDownload = useCan(Permissions.OrdersInvoice)
  const canSeeCustomer = useCan(Permissions.CustomersRead)
  const [target, setTarget] = useState<OrderStatus | null>(null)

  return (
    <>
      <div className="mb-6 flex flex-wrap items-start justify-between gap-4">
        <div className="space-y-2">
          <h1
            id="order-title"
            className="text-2xl font-bold tracking-tight md:text-[1.75rem]"
          >
            Commande {order.reference}
          </h1>
          <div className="flex flex-wrap items-center gap-2 text-sm">
            <StatusPill tone={paymentStatusTones[order.paymentStatus]}>
              {paymentStatusLabels[order.paymentStatus]}
            </StatusPill>
            <span className="text-muted-foreground">
              Passée le {formatDateTime(order.placedAt)}
            </span>
          </div>
        </div>
        {canDownload ? <ReceiptButton order={order} /> : null}
      </div>

      <Card className="mb-5">
        <div className="flex flex-wrap items-center justify-between gap-x-4 gap-y-4">
          <div className="min-w-0">
            <OrderProgress order={order} />
          </div>
          {canUpdate && order.nextStatuses.length > 0 ? (
            <div className="min-w-0 space-y-2">
              <h2 className="text-sm font-semibold">Étape suivante</h2>
              <div className="flex flex-wrap gap-2">
                {order.nextStatuses.map((status) => (
                  <NextStepButton
                    key={status}
                    status={status}
                    onClick={() => setTarget(status)}
                  />
                ))}
              </div>
            </div>
          ) : null}
        </div>
      </Card>

      <div className="grid gap-5 lg:grid-cols-3">
        <div className="min-w-0 space-y-5 lg:col-span-2">
          <Card>
            <CardTitle icon={Package}>Articles</CardTitle>
            <ul className="divide-y">
              {order.items.map((item, index) => (
                <li
                  key={`${item.productId ?? 'x'}-${item.variantId ?? 'p'}-${index}`}
                  className="flex items-center gap-3 py-3 first:pt-0"
                >
                  <span className="bg-muted size-14 shrink-0 overflow-hidden rounded-lg">
                    {item.imageUrl ? (
                      <img
                        src={mediaUrl(item.imageUrl)}
                        alt=""
                        className="size-full object-cover"
                      />
                    ) : null}
                  </span>
                  <span className="min-w-0 flex-1 text-sm">
                    {item.productId ? (
                      <Link
                        to={`/dashboard/products/${item.productId}`}
                        className="hover:text-primary block truncate font-medium"
                      >
                        {item.productName}
                      </Link>
                    ) : (
                      <span className="block truncate font-medium">
                        {item.productName}{' '}
                        <span className="text-muted-foreground font-normal">
                          (supprimé du catalogue)
                        </span>
                      </span>
                    )}
                    <span className="text-muted-foreground block text-xs">
                      {item.variantLabel ? `${item.variantLabel} · ` : ''}
                      Réf. {item.sku}
                    </span>
                    <span className="text-muted-foreground block text-xs tabular-nums">
                      {formatPrice(item.unitPrice)} × {item.quantity}
                    </span>
                  </span>
                  <span className="text-sm font-semibold tabular-nums">
                    {formatPrice(item.lineTotal)}
                  </span>
                </li>
              ))}
            </ul>
            <dl className="mt-4 space-y-2 border-t pt-4 text-sm">
              <Amount label="Sous-total" value={formatPrice(order.subtotal)} />
              {order.discount > 0 ? (
                <Amount
                  label={
                    order.couponCode
                      ? `Réduction (${order.couponCode})`
                      : 'Réduction'
                  }
                  value={`−${formatPrice(order.discount)}`}
                />
              ) : null}
              <Amount
                label="Livraison"
                value={
                  order.deliveryFee === 0
                    ? 'Gratuite'
                    : formatPrice(order.deliveryFee)
                }
              />
              <div className="flex justify-between border-t pt-3">
                <dt className="font-semibold">Total à encaisser</dt>
                <dd className="text-lg font-bold tabular-nums">
                  {formatPrice(order.total)}
                </dd>
              </div>
            </dl>
            <StockState order={order} />
          </Card>

          <Card>
            <CardTitle icon={MessageSquare}>
              Commentaires internes
              {order.commentCount ? ` (${order.commentCount})` : ''}
            </CardTitle>
            <OrderComments number={order.number} canComment={canComment} />
          </Card>
        </div>

        <div className="min-w-0 space-y-5">
          <Card>
            <CardTitle icon={User}>Client</CardTitle>
            <div className="space-y-1 text-sm">
              {canSeeCustomer ? (
                <Link
                  to={`/dashboard/customers/${order.customer.id}`}
                  className="text-primary block font-semibold hover:underline"
                >
                  {order.customer.fullName}
                </Link>
              ) : (
                <p className="font-semibold">{order.customer.fullName}</p>
              )}
              {order.customer.email ? (
                <p className="text-muted-foreground break-all">
                  {order.customer.email}
                </p>
              ) : null}
              {order.customer.phone ? (
                <p className="text-muted-foreground">{order.customer.phone}</p>
              ) : null}
              {order.customer.isBlocked ? (
                <StatusPill tone="danger" className="mt-1">
                  Client bloqué
                </StatusPill>
              ) : null}
            </div>
          </Card>

          <Card>
            <CardTitle icon={MapPin}>Livraison</CardTitle>
            <div className="space-y-1 text-sm">
              <p className="font-semibold">{order.shippingAddress.fullName}</p>
              <p className="text-muted-foreground">
                {order.shippingAddress.street},{' '}
                {order.shippingAddress.postalCode
                  ? `${order.shippingAddress.postalCode} `
                  : ''}
                {order.shippingAddress.city} (
                {order.shippingAddress.governorate})
              </p>
              <p className="text-muted-foreground">
                {order.shippingAddress.phone}
              </p>
              <p className="pt-2">
                <span className="font-medium">{order.deliveryMethodName}</span>
                {order.deliveryEstimatedDelay ? (
                  <span className="text-muted-foreground">
                    {' '}
                    · {order.deliveryEstimatedDelay}
                  </span>
                ) : null}
              </p>
            </div>
          </Card>

          <Card>
            <CardTitle icon={Banknote}>Paiement</CardTitle>
            <div className="space-y-1 text-sm">
              <p className="font-medium">Paiement à la livraison</p>
              <p className="text-muted-foreground">
                {paymentStatusLabels[order.paymentStatus]}
                {order.paidAt ? ` le ${formatDateTime(order.paidAt)}` : ''}
              </p>
            </div>
          </Card>

          {order.customerNote ? (
            <Card>
              <h2 className="mb-2 font-semibold">Message du client</h2>
              <p className="text-muted-foreground text-sm whitespace-pre-line">
                {order.customerNote}
              </p>
            </Card>
          ) : null}

          <Card>
            <h2 className="mb-4 font-semibold">Historique</h2>
            <History order={order} />
          </Card>
        </div>
      </div>

      <OrderStatusDialog
        order={order}
        to={target}
        onClose={() => setTarget(null)}
      />
    </>
  )
}

function ReceiptButton({ order }: { order: MerchantOrder }) {
  const [pending, setPending] = useState(false)

  async function download() {
    setPending(true)
    try {
      saveFile(
        await ordersApi.receipt(order.number),
        receiptFileName(order.number)
      )
    } catch (error) {
      toast.error(
        error instanceof Error ? error.message : 'Téléchargement impossible.'
      )
    } finally {
      setPending(false)
    }
  }

  return (
    <Button
      variant="outline"
      size="lg"
      onClick={download}
      disabled={pending}
      aria-busy={pending || undefined}
    >
      {pending ? (
        <Loader2 className="animate-spin" aria-hidden />
      ) : (
        <Download aria-hidden />
      )}
      Bon de commande (PDF)
    </Button>
  )
}

/** When the stock was taken / given back (D30), so the merchant knows where the units are. */
function StockState({ order }: { order: MerchantOrder }) {
  if (!order.stockDeductedAt) {
    return order.status === 'Pending' ? (
      <p className="text-muted-foreground mt-4 rounded-lg bg-[#F5F6FA] p-3 text-xs">
        Les articles sont réservés : le stock sera retiré à la confirmation.
      </p>
    ) : null
  }
  return (
    <p className="text-muted-foreground mt-4 rounded-lg bg-[#F5F6FA] p-3 text-xs">
      Stock retiré le {formatDateTime(order.stockDeductedAt)}
      {order.stockRestoredAt
        ? ` · remis en stock le ${formatDateTime(order.stockRestoredAt)}`
        : ''}
      .
    </p>
  )
}

function History({ order }: { order: MerchantOrder }) {
  const steps = [...order.history].reverse()
  return (
    <ol className="relative space-y-4 border-l pl-5">
      {steps.map((step, index) => (
        <li
          key={`${step.toStatus}-${step.changedAt}`}
          className="relative text-sm"
        >
          <span
            aria-hidden
            className={cn(
              'absolute top-1 -left-[26px] size-3 rounded-full border-2 border-white',
              index === 0 ? 'bg-primary' : 'bg-muted-foreground/40'
            )}
          />
          <p className="font-medium">{orderStatusLabels[step.toStatus]}</p>
          <p className="text-muted-foreground text-xs">
            {formatDateTime(step.changedAt)} · {step.changedBy}
          </p>
          {step.note ? (
            <p className="text-muted-foreground mt-1 text-xs italic">
              « {step.note} »
            </p>
          ) : null}
        </li>
      ))}
    </ol>
  )
}

function Card({
  children,
  className,
}: {
  children: ReactNode
  className?: string
}) {
  return (
    <div className={cn('rounded-2xl bg-white p-5 shadow-sm', className)}>
      {children}
    </div>
  )
}

function CardTitle({
  icon: Icon,
  children,
}: {
  icon: typeof User
  children: ReactNode
}) {
  return (
    <h2 className="mb-4 flex items-center gap-2 font-semibold">
      <Icon className="text-muted-foreground size-4" aria-hidden />
      {children}
    </h2>
  )
}

function Amount({ label, value }: { label: string; value: string }) {
  return (
    <div className="text-muted-foreground flex justify-between">
      <dt>{label}</dt>
      <dd className="text-foreground tabular-nums">{value}</dd>
    </div>
  )
}

const stepButton = 'h-8 gap-1.5 px-2.5 text-xs'

/**
 * Button that moves the order to `status`: the step's own colour and icon for the normal path, a soft red
 * button to cancel and an outlined orange one for a return.
 */
function NextStepButton({
  status,
  onClick,
}: {
  status: OrderStatus
  onClick: () => void
}) {
  const Icon = orderStatusIcons[status]
  const colors = orderStatusColors[status]
  const icon = <Icon className="size-4 shrink-0" aria-hidden />

  if (status === 'Cancelled') {
    // "Annuler" on medium screens so the steps and the buttons stay on one line; the full words otherwise.
    return (
      <Button
        variant="destructive"
        onClick={onClick}
        className={stepButton}
        aria-label={statusActionLabels[status]}
      >
        {icon}
        Annuler
        <span className="hidden max-lg:inline min-[1400px]:inline">
          la commande
        </span>
      </Button>
    )
  }
  if (status === 'Returned') {
    return (
      <Button
        variant="outline"
        onClick={onClick}
        className={stepButton}
        style={{ borderColor: colors.text, color: colors.text }}
      >
        {icon}
        {statusActionLabels[status]}
      </Button>
    )
  }
  return (
    <Button
      onClick={onClick}
      className={cn(stepButton, 'text-white hover:brightness-95')}
      style={{ backgroundColor: colors.text }}
    >
      {icon}
      {statusActionLabels[status]}
    </Button>
  )
}

import { useState } from 'react'
import { useNavigate } from 'react-router'
import { useQueryClient } from '@tanstack/react-query'
import { DropdownMenu } from 'radix-ui'
import { ExternalLink, Loader2, MoreVertical } from 'lucide-react'
import { toast } from 'sonner'
import { Button } from '@/components/ui/button'
import {
  Dialog,
  DialogContent,
  DialogDescription,
  DialogFooter,
  DialogHeader,
  DialogTitle,
} from '@/components/ui/dialog'
import { ApiError } from '@/lib/api-client'
import { cn } from '@/lib/utils'
import {
  orderStatusColors,
  orderStatusLabels,
  statusActionLabels,
} from './order-labels'
import { orderStatusIcons } from './order-icons'
import {
  orderKeys,
  useChangeOrderStatus,
  type MerchantOrderListItem,
  type OrderStatus,
} from './orders-api'

/** The next step of the normal path (D29). */
const nextStep: Partial<Record<OrderStatus, OrderStatus>> = {
  Pending: 'Confirmed',
  Confirmed: 'Preparing',
  Preparing: 'Shipped',
  Shipped: 'Delivered',
}

/** Statuses from which the API accepts a cancellation / a return (D29). */
const canCancelFrom: OrderStatus[] = ['Pending', 'Confirmed', 'Preparing']
const canReturnFrom: OrderStatus[] = ['Shipped', 'Delivered']

type FinalStep = 'Cancelled' | 'Returned'

/**
 * The ⋮ menu next to an order's status in the list: move it to its next step right here, cancel it, record a
 * return, or open its page. The next step applies at once; cancelling and returning ask for confirmation first.
 * The API refuses (409) a change on an order that someone else changed meanwhile: the list is then reloaded.
 */
export function OrderRowActions({
  order,
  canUpdate,
}: {
  order: MerchantOrderListItem
  canUpdate: boolean
}) {
  const navigate = useNavigate()
  const queryClient = useQueryClient()
  const change = useChangeOrderStatus(order.number)
  const [confirming, setConfirming] = useState<FinalStep | null>(null)
  const [restock, setRestock] = useState(true)

  const next = canUpdate ? nextStep[order.status] : undefined
  const cancellable = canUpdate && canCancelFrom.includes(order.status)
  const returnable = canUpdate && canReturnFrom.includes(order.status)

  async function move(to: OrderStatus) {
    try {
      await change.mutateAsync({
        from: order.status,
        to,
        note: null,
        restock: to === 'Returned' ? restock : null,
      })
      toast.success(
        `Commande ${order.reference} : ${orderStatusLabels[to].toLowerCase()}.`
      )
    } catch (error) {
      if (error instanceof ApiError && error.status === 409) {
        await queryClient.invalidateQueries({ queryKey: orderKeys.all })
      }
      toast.error(
        error instanceof Error ? error.message : 'Changement impossible.'
      )
    } finally {
      setConfirming(null)
      setRestock(true)
    }
  }

  return (
    <>
      <DropdownMenu.Root modal={false}>
        <DropdownMenu.Trigger
          aria-label={`Actions de la commande ${order.reference}`}
          disabled={change.isPending}
          className="text-muted-foreground hover:bg-muted hover:text-foreground focus-visible:ring-ring/50 data-[state=open]:bg-muted rounded-md p-1 outline-none focus-visible:ring-3 disabled:opacity-50"
        >
          {change.isPending && !confirming ? (
            <Loader2 className="size-4 animate-spin" aria-hidden />
          ) : (
            <MoreVertical className="size-4" aria-hidden />
          )}
        </DropdownMenu.Trigger>
        <DropdownMenu.Portal>
          <DropdownMenu.Content
            align="start"
            sideOffset={4}
            className="data-[state=open]:animate-in data-[state=open]:fade-in-0 z-50 min-w-56 rounded-xl border bg-white p-1 text-sm shadow-lg"
          >
            {next ? (
              <StepItem status={next} onSelect={() => move(next)} />
            ) : null}
            {cancellable ? (
              <StepItem
                status="Cancelled"
                onSelect={() => setConfirming('Cancelled')}
              />
            ) : null}
            {returnable ? (
              <StepItem
                status="Returned"
                onSelect={() => setConfirming('Returned')}
              />
            ) : null}
            {next || cancellable || returnable ? (
              <DropdownMenu.Separator className="bg-border mx-1 my-1 h-px" />
            ) : null}
            <DropdownMenu.Item
              onSelect={() => navigate(`/dashboard/orders/${order.number}`)}
              className="data-[highlighted]:bg-muted flex cursor-pointer items-center gap-2 rounded-lg px-2.5 py-2 outline-none select-none"
            >
              <ExternalLink className="size-4 shrink-0" aria-hidden />
              Voir les détails
            </DropdownMenu.Item>
          </DropdownMenu.Content>
        </DropdownMenu.Portal>
      </DropdownMenu.Root>

      <Dialog
        open={confirming !== null}
        onOpenChange={(open) =>
          !open && !change.isPending && setConfirming(null)
        }
      >
        <DialogContent className="sm:max-w-md" showCloseButton={false}>
          {confirming ? (
            <ConfirmFinalStep
              order={order}
              to={confirming}
              restock={restock}
              onRestockChange={setRestock}
              pending={change.isPending}
              onCancel={() => setConfirming(null)}
              onConfirm={() => move(confirming)}
            />
          ) : null}
        </DialogContent>
      </Dialog>
    </>
  )
}

/** A menu line that moves the order to `status`, in that status's colour and icon. */
function StepItem({
  status,
  onSelect,
}: {
  status: OrderStatus
  onSelect: () => void
}) {
  const Icon = orderStatusIcons[status]
  const colors = orderStatusColors[status]
  const [highlighted, setHighlighted] = useState(false)
  return (
    <DropdownMenu.Item
      onSelect={onSelect}
      onFocus={() => setHighlighted(true)}
      onBlur={() => setHighlighted(false)}
      onPointerLeave={() => setHighlighted(false)}
      style={{
        color: colors.text,
        backgroundColor: highlighted ? colors.background : undefined,
      }}
      className="flex cursor-pointer items-center gap-2 rounded-lg px-2.5 py-2 font-medium outline-none select-none"
    >
      <Icon className="size-4 shrink-0" aria-hidden />
      {status === 'Returned'
        ? 'Marquer comme retournée'
        : statusActionLabels[status]}
    </DropdownMenu.Item>
  )
}

function ConfirmFinalStep({
  order,
  to,
  restock,
  onRestockChange,
  pending,
  onCancel,
  onConfirm,
}: {
  order: MerchantOrderListItem
  to: FinalStep
  restock: boolean
  onRestockChange: (value: boolean) => void
  pending: boolean
  onCancel: () => void
  onConfirm: () => void
}) {
  const Icon = orderStatusIcons[to]
  const label =
    to === 'Cancelled' ? 'Annuler la commande' : 'Marquer comme retournée'

  return (
    <>
      <DialogHeader>
        <DialogTitle>
          {to === 'Cancelled'
            ? `Annuler la commande ${order.reference} ?`
            : `Marquer la commande ${order.reference} comme retournée ?`}
        </DialogTitle>
        <DialogDescription>
          {to === 'Cancelled'
            ? order.status === 'Pending'
              ? "Aucun stock n'a été retiré : rien ne change dans le stock. Le client sera prévenu. Ce changement est définitif."
              : 'Les articles seront remis en stock et le client sera prévenu. Ce changement est définitif.'
            : order.status === 'Delivered'
              ? 'Le paiement sera enregistré comme remboursé. Ce changement est définitif.'
              : 'Le colis refusé sera enregistré comme non payé. Ce changement est définitif.'}
        </DialogDescription>
      </DialogHeader>
      {to === 'Returned' ? (
        <label className="flex items-start gap-2 text-sm">
          <input
            type="checkbox"
            checked={restock}
            onChange={(event) => onRestockChange(event.target.checked)}
            className="accent-primary mt-0.5 size-4"
          />
          <span>
            <span className="font-medium">Remettre en stock</span>
            <span className="text-muted-foreground block">
              Décochez si les articles revenus sont abîmés.
            </span>
          </span>
        </label>
      ) : null}
      <DialogFooter>
        <Button
          variant="outline"
          size="lg"
          onClick={onCancel}
          disabled={pending}
        >
          Retour
        </Button>
        <Button
          size="lg"
          onClick={onConfirm}
          disabled={pending}
          aria-busy={pending || undefined}
          className={cn('text-white hover:brightness-95')}
          style={{ backgroundColor: orderStatusColors[to].text }}
        >
          {pending ? (
            <Loader2 className="animate-spin" aria-hidden />
          ) : (
            <Icon className="size-4 shrink-0" aria-hidden />
          )}
          {label}
        </Button>
      </DialogFooter>
    </>
  )
}

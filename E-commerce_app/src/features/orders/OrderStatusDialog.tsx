import { useState } from 'react'
import { useQueryClient } from '@tanstack/react-query'
import { Loader2 } from 'lucide-react'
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
import { FormAlert } from '@/components/shared/FormAlert'
import { TextAreaField } from '@/components/shared/TextAreaField'
import { ApiError } from '@/lib/api-client'
import { formatPrice } from '@/lib/money'
import {
  orderStatusColors,
  orderStatusLabels,
  statusActionLabels,
} from './order-labels'
import { orderStatusIcons } from './order-icons'
import {
  orderKeys,
  useChangeOrderStatus,
  type MerchantOrder,
  type OrderStatus,
} from './orders-api'

const NOTE_MAX = 500

/** What the change will do, in plain words (D30: stock and payment follow the status). */
function consequences(order: MerchantOrder, to: OrderStatus, restock: boolean) {
  const units = order.items.reduce((sum, item) => sum + item.quantity, 0)
  const stockTaken =
    order.stockDeductedAt !== null && order.stockRestoredAt === null
  const lines: string[] = []

  switch (to) {
    case 'Confirmed':
      lines.push(
        `${units} article${units > 1 ? 's' : ''} ${units > 1 ? 'seront retirés' : 'sera retiré'} du stock maintenant.`
      )
      break
    case 'Delivered':
      lines.push(
        `Le paiement de ${formatPrice(order.total)} sera enregistré comme encaissé.`
      )
      break
    case 'Cancelled':
      lines.push(
        stockTaken
          ? 'Les articles seront remis en stock.'
          : "Aucun stock n'a été retiré pour cette commande : rien ne change dans le stock."
      )
      break
    case 'Returned':
      if (stockTaken) {
        lines.push(
          restock
            ? 'Les articles seront remis en stock.'
            : 'Les articles ne seront pas remis en stock.'
        )
      }
      lines.push(
        order.status === 'Delivered'
          ? 'Le paiement sera enregistré comme remboursé.'
          : 'Le colis refusé sera enregistré comme non payé.'
      )
      break
  }

  if (['Confirmed', 'Shipped', 'Delivered', 'Cancelled'].includes(to)) {
    lines.push('Le client sera prévenu.')
  }
  return lines
}

/**
 * Confirms a status change (US-021). Sends the status the merchant saw: if someone else changed the order
 * meanwhile, the API refuses (409) and the page reloads the order instead of applying a stale change.
 */
export function OrderStatusDialog({
  order,
  to,
  onClose,
}: {
  order: MerchantOrder
  to: OrderStatus | null
  onClose: () => void
}) {
  const change = useChangeOrderStatus(order.number)
  const queryClient = useQueryClient()
  const [note, setNote] = useState('')
  const [restock, setRestock] = useState(true)
  const [error, setError] = useState<string | null>(null)

  const open = to !== null
  const final = to === 'Cancelled' || to === 'Returned'
  const askRestock =
    to === 'Returned' &&
    order.stockDeductedAt !== null &&
    order.stockRestoredAt === null

  function close() {
    if (change.isPending) return
    setNote('')
    setRestock(true)
    setError(null)
    onClose()
  }

  async function submit() {
    if (!to) return
    setError(null)
    try {
      const result = await change.mutateAsync({
        from: order.status,
        to,
        note: note.trim() || null,
        restock: to === 'Returned' ? restock : null,
      })
      toast.success(
        `Commande ${order.reference} : ${orderStatusLabels[result.order.status].toLowerCase()}.`
      )
      for (const notice of result.notices) toast.warning(notice)
      setNote('')
      setRestock(true)
      onClose()
    } catch (caught) {
      if (caught instanceof ApiError && caught.status === 409) {
        // Someone changed the order meanwhile: show its real state instead of applying a stale change.
        toast.error(caught.message)
        await queryClient.invalidateQueries({ queryKey: orderKeys.all })
        setNote('')
        setRestock(true)
        onClose()
        return
      }
      setError(
        caught instanceof Error ? caught.message : 'Changement impossible.'
      )
    }
  }

  return (
    <Dialog open={open} onOpenChange={(next) => !next && close()}>
      <DialogContent className="sm:max-w-md">
        {to ? (
          <>
            <DialogHeader>
              <DialogTitle>{statusActionLabels[to]}</DialogTitle>
              <DialogDescription>
                Commande {order.reference} : « {orderStatusLabels[order.status]}{' '}
                » → « {orderStatusLabels[to]} ».
                {final ? ' Ce changement est définitif.' : ''}
              </DialogDescription>
            </DialogHeader>

            <ul className="text-muted-foreground list-disc space-y-1 pl-5 text-sm">
              {consequences(order, to, restock).map((line) => (
                <li key={line}>{line}</li>
              ))}
            </ul>

            {askRestock ? (
              <label className="flex items-start gap-2 text-sm">
                <input
                  type="checkbox"
                  checked={restock}
                  onChange={(event) => setRestock(event.target.checked)}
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

            <TextAreaField
              label="Note (facultatif)"
              hint="Visible seulement par votre équipe, dans l'historique."
              value={note}
              maxLength={NOTE_MAX}
              onChange={(event) => setNote(event.target.value)}
            />

            {error ? <FormAlert>{error}</FormAlert> : null}

            <DialogFooter>
              <Button
                variant="outline"
                size="lg"
                onClick={close}
                disabled={change.isPending}
              >
                Retour
              </Button>
              <Button
                size="lg"
                onClick={submit}
                disabled={change.isPending}
                aria-busy={change.isPending || undefined}
                // The colour and icon of the step the order moves to (same as the page's buttons).
                className="text-white hover:brightness-95"
                style={{ backgroundColor: orderStatusColors[to].text }}
              >
                {change.isPending ? (
                  <Loader2 className="animate-spin" aria-hidden />
                ) : (
                  <TargetIcon status={to} />
                )}
                {statusActionLabels[to]}
              </Button>
            </DialogFooter>
          </>
        ) : null}
      </DialogContent>
    </Dialog>
  )
}

function TargetIcon({ status }: { status: OrderStatus }) {
  const Icon = orderStatusIcons[status]
  return <Icon className="size-4 shrink-0" aria-hidden />
}

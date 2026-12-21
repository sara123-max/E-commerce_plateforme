import { useState } from 'react'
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
import { TextAreaField } from '@/components/shared/TextAreaField'
import { TextField } from '@/components/shared/TextField'
import { billingPeriodLabels } from '@/features/subscription/subscription-labels'
import { amountToText, formatPrice, parseAmount } from '@/lib/money'
import { useAdminMutations } from './admin-api'

/** What the dialog needs to know about the request to confirm. */
export interface PaymentToConfirm {
  id: number
  storeName: string
  planName: string | null
  billingPeriod: 'Monthly' | 'Yearly' | null
  price: number | null
}

/**
 * Records an offline payment (cash, transfer, cheque) for a pending request (D41): the amount received (the requested
 * price by default) and an internal note. The plan starts at once, or at the end of the running period for a renewal.
 */
export function ConfirmPaymentDialog({
  payment,
  onClose,
}: {
  payment: PaymentToConfirm | null
  onClose: () => void
}) {
  return (
    <Dialog open={payment !== null} onOpenChange={(open) => !open && onClose()}>
      <DialogContent className="sm:max-w-md">
        {payment ? (
          <PaymentForm key={payment.id} payment={payment} onClose={onClose} />
        ) : null}
      </DialogContent>
    </Dialog>
  )
}

function PaymentForm({
  payment,
  onClose,
}: {
  payment: PaymentToConfirm
  onClose: () => void
}) {
  const { confirmPayment } = useAdminMutations()
  const [amount, setAmount] = useState(amountToText(payment.price))
  const [note, setNote] = useState('')
  const parsed = parseAmount(amount)
  const amountError =
    parsed === null
      ? undefined
      : Number.isNaN(parsed) || parsed <= 0
        ? 'Indiquez un montant positif, avec au plus 3 décimales.'
        : undefined
  const noteError = note.length > 500 ? '500 caractères au maximum.' : undefined

  async function submit(event: React.FormEvent) {
    event.preventDefault()
    if (amountError || noteError) return
    try {
      await confirmPayment.mutateAsync({
        id: payment.id,
        amountPaid: parsed,
        note: note.trim() || null,
      })
      toast.success(
        `Paiement confirmé : ${payment.storeName} passe à la formule ${payment.planName}.`
      )
      onClose()
    } catch (caught) {
      toast.error(
        caught instanceof Error ? caught.message : 'Confirmation impossible.'
      )
    }
  }

  return (
    <form onSubmit={submit} className="space-y-4" noValidate>
      <DialogHeader>
        <DialogTitle>Confirmer le paiement</DialogTitle>
        <DialogDescription>
          {payment.storeName} · formule {payment.planName}
          {payment.billingPeriod
            ? ` (${billingPeriodLabels[payment.billingPeriod]})`
            : ''}
          {payment.price !== null
            ? ` · prix demandé ${formatPrice(payment.price)}`
            : ''}
        </DialogDescription>
      </DialogHeader>
      <TextField
        label="Montant reçu (DT)"
        inputMode="decimal"
        value={amount}
        onChange={(event) => setAmount(event.target.value)}
        error={amountError}
        hint="Laissez vide pour enregistrer le prix demandé."
      />
      <TextAreaField
        label="Note interne (facultatif)"
        value={note}
        onChange={(event) => setNote(event.target.value)}
        error={noteError}
        hint="Mode de paiement, référence du virement… Jamais montrée au marchand."
        rows={3}
      />
      <DialogFooter>
        <Button type="button" variant="outline" size="lg" onClick={onClose}>
          Annuler
        </Button>
        <Button
          type="submit"
          size="lg"
          disabled={confirmPayment.isPending}
          aria-busy={confirmPayment.isPending || undefined}
        >
          {confirmPayment.isPending ? (
            <Loader2 className="animate-spin" aria-hidden />
          ) : null}
          Confirmer le paiement
        </Button>
      </DialogFooter>
    </form>
  )
}

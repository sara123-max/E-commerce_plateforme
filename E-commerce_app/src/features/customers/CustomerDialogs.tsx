import { useState, type FormEvent } from 'react'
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
import { useCustomerActions, type CustomerDetails } from './customers-api'

const NAME_MAX = 150
const REASON_MAX = 500

function errorText(error: unknown, fallback: string) {
  return error instanceof Error ? error.message : fallback
}

/** Corrects the customer's name (D33). The email and phone are the login: they are not editable here. */
export function RenameCustomerDialog({
  customer,
  open,
  onOpenChange,
}: {
  customer: CustomerDetails
  open: boolean
  onOpenChange: (open: boolean) => void
}) {
  const { rename } = useCustomerActions(customer.id)
  const [name, setName] = useState(customer.fullName)
  const [error, setError] = useState<string>()

  function close(next: boolean) {
    if (rename.isPending) return
    if (!next) {
      setName(customer.fullName)
      setError(undefined)
    }
    onOpenChange(next)
  }

  async function submit(event: FormEvent) {
    event.preventDefault()
    const value = name.trim()
    if (!value) {
      setError('Le nom complet est obligatoire.')
      return
    }
    try {
      await rename.mutateAsync(value)
      toast.success('Nom du client modifié.')
      setError(undefined)
      onOpenChange(false)
    } catch (caught) {
      setError(errorText(caught, 'Modification impossible.'))
    }
  }

  return (
    <Dialog open={open} onOpenChange={close}>
      <DialogContent className="sm:max-w-md">
        <form onSubmit={submit} noValidate className="space-y-4">
          <DialogHeader>
            <DialogTitle>Modifier le nom</DialogTitle>
            <DialogDescription>
              L'e-mail et le téléphone servent à la connexion du client : ils ne
              se modifient pas ici.
            </DialogDescription>
          </DialogHeader>
          <TextField
            label="Nom complet"
            value={name}
            maxLength={NAME_MAX}
            onChange={(event) => setName(event.target.value)}
            error={error}
            autoFocus
          />
          <DialogFooter>
            <Button
              type="button"
              variant="outline"
              size="lg"
              onClick={() => close(false)}
              disabled={rename.isPending}
            >
              Annuler
            </Button>
            <Button
              type="submit"
              size="lg"
              disabled={rename.isPending}
              aria-busy={rename.isPending || undefined}
            >
              {rename.isPending ? (
                <Loader2 className="animate-spin" aria-hidden />
              ) : null}
              Enregistrer
            </Button>
          </DialogFooter>
        </form>
      </DialogContent>
    </Dialog>
  )
}

/** Blocks the customer with a required reason (D33): no login, open sessions refused at once. */
export function BlockCustomerDialog({
  customer,
  open,
  onOpenChange,
}: {
  customer: CustomerDetails
  open: boolean
  onOpenChange: (open: boolean) => void
}) {
  const { block } = useCustomerActions(customer.id)
  const [reason, setReason] = useState('')
  const [error, setError] = useState<string>()

  function close(next: boolean) {
    if (block.isPending) return
    if (!next) {
      setReason('')
      setError(undefined)
    }
    onOpenChange(next)
  }

  async function submit(event: FormEvent) {
    event.preventDefault()
    const value = reason.trim()
    if (!value) {
      setError('Indiquez la raison du blocage.')
      return
    }
    try {
      await block.mutateAsync(value)
      toast.success(`${customer.fullName} est bloqué.`)
      setReason('')
      setError(undefined)
      onOpenChange(false)
    } catch (caught) {
      setError(errorText(caught, 'Blocage impossible.'))
    }
  }

  return (
    <Dialog open={open} onOpenChange={close}>
      <DialogContent className="sm:max-w-md">
        <form onSubmit={submit} noValidate className="space-y-4">
          <DialogHeader>
            <DialogTitle>Bloquer {customer.fullName} ?</DialogTitle>
            <DialogDescription>
              Le client ne pourra plus se connecter ni commander. Ses commandes
              en cours ne sont pas annulées.
            </DialogDescription>
          </DialogHeader>
          <TextAreaField
            label="Raison du blocage"
            hint="Visible seulement par votre équipe."
            value={reason}
            maxLength={REASON_MAX}
            onChange={(event) => setReason(event.target.value)}
            error={error}
            autoFocus
          />
          <DialogFooter>
            <Button
              type="button"
              variant="outline"
              size="lg"
              onClick={() => close(false)}
              disabled={block.isPending}
            >
              Annuler
            </Button>
            <Button
              type="submit"
              size="lg"
              className="bg-destructive hover:bg-destructive/90 text-white"
              disabled={block.isPending}
              aria-busy={block.isPending || undefined}
            >
              {block.isPending ? (
                <Loader2 className="animate-spin" aria-hidden />
              ) : null}
              Bloquer
            </Button>
          </DialogFooter>
        </form>
      </DialogContent>
    </Dialog>
  )
}

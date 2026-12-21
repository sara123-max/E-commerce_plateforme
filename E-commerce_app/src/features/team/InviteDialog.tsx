import { useState, type FormEvent } from 'react'
import { Loader2, Send } from 'lucide-react'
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
import { SelectField } from '@/components/shared/SelectField'
import { TextField } from '@/components/shared/TextField'
import { roleLabels, type StoreRole } from '@/features/auth/api/types'
import { ApiError } from '@/lib/api-client'
import { roleDescriptions } from './team-labels'
import { useTeamMutations } from './team-api'

type Errors = { contact?: string; role?: string }

/** A rough check before sending (the server normalises and checks again): an email, or 8+ digits. */
function contactError(contact: string): string | undefined {
  const value = contact.trim()
  if (!value) {
    return "Indiquez l'adresse e-mail ou le numéro de téléphone de la personne."
  }
  if (value.includes('@')) {
    return /^[^@\s]+@[^@\s]+\.[^@\s]+$/.test(value)
      ? undefined
      : 'Adresse e-mail invalide.'
  }
  return value.replace(/\D/g, '').length >= 8
    ? undefined
    : 'Numéro de téléphone invalide.'
}

/**
 * Invites a person to the team (US-010, D52): email or phone, and the role chosen here. The person receives a link
 * valid 7 days; the invitation takes a seat of the plan until it is accepted, cancelled or expired.
 */
export function InviteDialog({
  roles,
  open,
  onOpenChange,
}: {
  /** Roles the signed-in user may give. */
  roles: StoreRole[]
  open: boolean
  onOpenChange: (open: boolean) => void
}) {
  const { invite } = useTeamMutations()
  const [contact, setContact] = useState('')
  const [role, setRole] = useState<StoreRole>(
    roles[roles.length - 1] ?? 'CustomerService'
  )
  const [errors, setErrors] = useState<Errors>({})
  const [formError, setFormError] = useState<string>()

  function close(next: boolean) {
    if (invite.isPending) return
    if (!next) {
      setContact('')
      setErrors({})
      setFormError(undefined)
    }
    onOpenChange(next)
  }

  async function submit(event: FormEvent) {
    event.preventDefault()
    setFormError(undefined)
    const found = contactError(contact)
    setErrors({ contact: found })
    if (found) return
    try {
      const created = await invite.mutateAsync({
        contact: contact.trim(),
        role,
      })
      toast.success(
        created.channel === 'Email'
          ? `Invitation envoyée par e-mail à ${created.contact}.`
          : `Invitation envoyée par SMS au ${created.contact}.`
      )
      close(false)
    } catch (caught) {
      if (caught instanceof ApiError) {
        const fields = caught.fieldErrors
        const known: Errors = {
          contact: fields.contact?.[0],
          role: fields.role?.[0],
        }
        setErrors(known)
        if (!known.contact && !known.role) setFormError(caught.message)
      } else {
        setFormError("L'invitation n'a pas pu être envoyée.")
      }
    }
  }

  return (
    <Dialog open={open} onOpenChange={close}>
      <DialogContent className="sm:max-w-lg">
        <form onSubmit={submit} noValidate className="space-y-4">
          <DialogHeader>
            <DialogTitle>Inviter un membre</DialogTitle>
            <DialogDescription>
              La personne reçoit un lien valable 7 jours pour rejoindre la
              boutique, avec un compte existant ou un nouveau compte. Le lien ne
              sert qu'une fois.
            </DialogDescription>
          </DialogHeader>
          {formError ? <FormAlert>{formError}</FormAlert> : null}
          <TextField
            label="E-mail ou téléphone"
            value={contact}
            autoComplete="off"
            placeholder="prenom@mail.tn ou 98 123 456"
            onChange={(event) => {
              setContact(event.target.value)
              if (errors.contact) setErrors({ ...errors, contact: undefined })
            }}
            error={errors.contact}
            autoFocus
          />
          <SelectField
            label="Rôle"
            value={role}
            onChange={(event) => setRole(event.target.value as StoreRole)}
            error={errors.role}
            hint={roleDescriptions[role]}
          >
            {roles.map((value) => (
              <option key={value} value={value}>
                {roleLabels[value]}
              </option>
            ))}
          </SelectField>
          <DialogFooter>
            <Button
              type="button"
              variant="outline"
              size="lg"
              onClick={() => close(false)}
              disabled={invite.isPending}
            >
              Annuler
            </Button>
            <Button type="submit" size="lg" disabled={invite.isPending}>
              {invite.isPending ? (
                <Loader2 className="size-4 animate-spin" aria-hidden />
              ) : (
                <Send className="size-4" aria-hidden />
              )}
              Envoyer l'invitation
            </Button>
          </DialogFooter>
        </form>
      </DialogContent>
    </Dialog>
  )
}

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
import { FormAlert } from '@/components/shared/FormAlert'
import { SelectField } from '@/components/shared/SelectField'
import { TextField } from '@/components/shared/TextField'
import { ApiError } from '@/lib/api-client'
import { parseAmount } from '@/lib/money'
import { couponTypeLabels } from './coupon-labels'
import {
  useCouponMutations,
  type Coupon,
  type CouponInput,
  type CouponType,
} from './coupons-api'

const CODE_PATTERN = /^[A-Z0-9_-]{3,30}$/

interface FormValues {
  code: string
  type: CouponType
  value: string
  startsOn: string
  endsOn: string
  maxUses: string
  isActive: boolean
}

type FieldName = 'code' | 'value' | 'startsOn' | 'endsOn' | 'maxUses'
type Errors = Partial<Record<FieldName, string>>

function valuesOf(coupon: Coupon | null): FormValues {
  return {
    code: coupon?.code ?? '',
    type: coupon?.type ?? 'Percentage',
    value: coupon ? String(coupon.value).replace('.', ',') : '',
    startsOn: coupon?.startsOn ?? '',
    endsOn: coupon?.endsOn ?? '',
    maxUses: coupon?.maxUses?.toString() ?? '',
    isActive: coupon?.isActive ?? true,
  }
}

/** Same rules as the server (Coupon / CouponFieldsValidator); the server checks them again. */
function check(values: FormValues): { input?: CouponInput; errors: Errors } {
  const errors: Errors = {}
  const code = values.code.replace(/\s/g, '').toUpperCase()
  if (!CODE_PATTERN.test(code)) {
    errors.code =
      'Le code contient 3 à 30 caractères : lettres sans accent, chiffres, - ou _.'
  }
  const value = parseAmount(values.value)
  if (values.type === 'Percentage') {
    if (
      value === null ||
      Number.isNaN(value) ||
      value <= 0 ||
      value > 100 ||
      Math.round(value * 100) !== value * 100
    ) {
      errors.value =
        'Le pourcentage doit être compris entre 0 et 100 (2 décimales au plus).'
    }
  } else if (value === null || Number.isNaN(value) || value <= 0) {
    errors.value = 'Le montant doit être supérieur à 0 (3 décimales au plus).'
  }
  if (values.startsOn && values.endsOn && values.endsOn < values.startsOn) {
    errors.endsOn = 'La date de fin doit être après la date de début.'
  }
  const maxUses = values.maxUses.trim()
  if (maxUses !== '' && !/^[1-9]\d{0,6}$/.test(maxUses)) {
    errors.maxUses =
      "Le nombre d'utilisations doit être d'au moins 1 (laissez vide pour illimité)."
  }
  if (Object.keys(errors).length > 0) return { errors }
  return {
    errors,
    input: {
      code,
      type: values.type,
      value: value!,
      startsOn: values.startsOn || null,
      endsOn: values.endsOn || null,
      maxUses: maxUses === '' ? null : Number(maxUses),
      isActive: values.isActive,
    },
  }
}

/**
 * Creates or changes a promo code (US-038/039, D35). The code is stored in capitals; dates are shop days,
 * both included; an empty maximum means unlimited. Uses already made are never reset.
 */
export function CouponFormDialog({
  coupon,
  open,
  onOpenChange,
}: {
  /** null: a new coupon. */
  coupon: Coupon | null
  open: boolean
  onOpenChange: (open: boolean) => void
}) {
  const { create, update } = useCouponMutations()
  const [values, setValues] = useState(() => valuesOf(coupon))
  const [errors, setErrors] = useState<Errors>({})
  const [formError, setFormError] = useState<string>()
  const pending = create.isPending || update.isPending

  function set<K extends keyof FormValues>(key: K, value: FormValues[K]) {
    setValues((current) => ({ ...current, [key]: value }))
    if (key in errors)
      setErrors((current) => ({ ...current, [key]: undefined }))
  }

  function close(next: boolean) {
    if (pending) return
    if (!next) {
      setValues(valuesOf(coupon))
      setErrors({})
      setFormError(undefined)
    }
    onOpenChange(next)
  }

  async function submit(event: FormEvent) {
    event.preventDefault()
    setFormError(undefined)
    const { input, errors: found } = check(values)
    setErrors(found)
    if (!input) return
    try {
      if (coupon) {
        await update.mutateAsync({ id: coupon.id, input })
        toast.success(`Coupon ${input.code} modifié.`)
      } else {
        await create.mutateAsync(input)
        toast.success(`Coupon ${input.code} créé.`)
      }
      setErrors({})
      onOpenChange(false)
      if (!coupon) setValues(valuesOf(null))
    } catch (caught) {
      if (caught instanceof ApiError) {
        const fields = caught.fieldErrors
        const known: Errors = {}
        for (const name of [
          'code',
          'value',
          'startsOn',
          'endsOn',
          'maxUses',
        ] as const) {
          if (fields[name]?.[0]) known[name] = fields[name][0]
        }
        setErrors(known)
        if (Object.keys(known).length === 0) setFormError(caught.message)
      } else {
        setFormError('Enregistrement impossible.')
      }
    }
  }

  const percent = values.type === 'Percentage'

  return (
    <Dialog open={open} onOpenChange={close}>
      <DialogContent className="sm:max-w-lg">
        <form onSubmit={submit} noValidate className="space-y-4">
          <DialogHeader>
            <DialogTitle>
              {coupon ? `Modifier le coupon ${coupon.code}` : 'Nouveau coupon'}
            </DialogTitle>
            <DialogDescription>
              Le client saisit ce code au moment de commander. La réduction
              s'applique au sous-total des articles.
            </DialogDescription>
          </DialogHeader>
          {formError ? <FormAlert>{formError}</FormAlert> : null}
          <TextField
            label="Code"
            value={values.code}
            maxLength={30}
            autoComplete="off"
            spellCheck={false}
            className="uppercase"
            placeholder="ETE2026"
            onChange={(event) => set('code', event.target.value)}
            error={errors.code}
            hint="Lettres, chiffres, - ou _. Enregistré en majuscules."
            autoFocus
          />
          <div className="grid gap-4 sm:grid-cols-2">
            <SelectField
              label="Type de réduction"
              value={values.type}
              onChange={(event) =>
                set('type', event.target.value as CouponType)
              }
            >
              {Object.entries(couponTypeLabels).map(([value, label]) => (
                <option key={value} value={value}>
                  {label}
                </option>
              ))}
            </SelectField>
            <TextField
              label={percent ? 'Réduction (%)' : 'Réduction (DT)'}
              value={values.value}
              inputMode="decimal"
              placeholder={percent ? '10' : '20,000'}
              onChange={(event) => set('value', event.target.value)}
              error={errors.value}
            />
          </div>
          <div className="grid gap-4 sm:grid-cols-2">
            <TextField
              label="Valable à partir du"
              type="date"
              value={values.startsOn}
              onChange={(event) => set('startsOn', event.target.value)}
              error={errors.startsOn}
              hint="Vide : dès maintenant."
            />
            <TextField
              label="Jusqu'au (inclus)"
              type="date"
              value={values.endsOn}
              min={values.startsOn || undefined}
              onChange={(event) => set('endsOn', event.target.value)}
              error={errors.endsOn}
              hint="Vide : sans fin."
            />
          </div>
          <TextField
            label="Nombre maximal d'utilisations"
            value={values.maxUses}
            inputMode="numeric"
            onChange={(event) => set('maxUses', event.target.value)}
            error={errors.maxUses}
            hint={
              coupon && coupon.usedCount > 0
                ? `Vide : illimité. Déjà utilisé ${coupon.usedCount} fois.`
                : 'Vide : illimité. Chaque commande passée avec le code compte pour une utilisation.'
            }
          />
          <label className="flex items-center gap-3 text-sm">
            <input
              type="checkbox"
              className="accent-primary size-4"
              checked={values.isActive}
              onChange={(event) => set('isActive', event.target.checked)}
            />
            <span>
              <span className="font-medium">Coupon actif</span>
              <span className="text-muted-foreground block">
                Décochez pour l'arrêter sans le supprimer.
              </span>
            </span>
          </label>
          <DialogFooter>
            <Button
              type="button"
              variant="outline"
              size="lg"
              onClick={() => close(false)}
              disabled={pending}
            >
              Annuler
            </Button>
            <Button
              type="submit"
              size="lg"
              disabled={pending}
              aria-busy={pending || undefined}
            >
              {pending ? (
                <Loader2 className="animate-spin" aria-hidden />
              ) : null}
              {coupon ? 'Enregistrer' : 'Créer le coupon'}
            </Button>
          </DialogFooter>
        </form>
      </DialogContent>
    </Dialog>
  )
}

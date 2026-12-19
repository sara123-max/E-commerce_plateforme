import { useState } from 'react'
import { useForm, useWatch } from 'react-hook-form'
import { zodResolver } from '@hookform/resolvers/zod'
import { ArrowRight, Loader2 } from 'lucide-react'
import { toast } from 'sonner'
import { z } from 'zod'
import { Button } from '@/components/ui/button'
import {
  Dialog,
  DialogContent,
  DialogDescription,
  DialogFooter,
  DialogHeader,
  DialogTitle,
} from '@/components/ui/dialog'
import { TextField } from '@/components/shared/TextField'
import { SelectField } from '@/components/shared/SelectField'
import { FormAlert } from '@/components/shared/FormAlert'
import { SubmitButton } from '@/components/shared/SubmitButton'
import { applyServerErrors } from '@/lib/form-errors'
import { cn } from '@/lib/utils'
import { useProduct, type ProductDetails } from '../products/products-api'
import { useRecordStockMovement, type StockMovementType } from './stock-api'
import { movementTypeLabels } from './stock-labels'

export interface StockMovementPreset {
  type?: StockMovementType
  variantId?: number | null
}

const schema = z
  .object({
    type: z.enum(['In', 'Out', 'Adjustment']),
    variantId: z.string(),
    quantity: z.string().trim(),
    reason: z
      .string()
      .max(300, 'Le motif est trop long (300 caractères maximum).'),
    reference: z
      .string()
      .max(100, 'La référence est trop longue (100 caractères maximum).'),
  })
  .superRefine((values, ctx) => {
    const isCount = values.type === 'Adjustment'
    const quantity = Number(values.quantity)
    if (
      !/^\d+$/.test(values.quantity) ||
      quantity > 1_000_000 ||
      (!isCount && quantity < 1)
    ) {
      ctx.addIssue({
        code: 'custom',
        path: ['quantity'],
        message: isCount
          ? 'Le stock compté doit être un nombre entier entre 0 et 1 000 000.'
          : 'La quantité doit être un nombre entier entre 1 et 1 000 000.',
      })
    }
    if (values.type !== 'In' && values.reason.trim() === '') {
      ctx.addIssue({
        code: 'custom',
        path: ['reason'],
        message: 'Indiquez le motif (casse, perte, inventaire…).',
      })
    }
  })

type MovementForm = z.infer<typeof schema>

const typeHelp: Record<StockMovementType, string> = {
  In: 'Réception de marchandise : le stock augmente.',
  Out: 'Casse, perte, échantillon… : le stock diminue.',
  Adjustment: 'Après un comptage : le stock prend la valeur comptée.',
}

const quantityLabels: Record<StockMovementType, string> = {
  In: 'Quantité reçue',
  Out: 'Quantité sortie',
  Adjustment: 'Stock compté',
}

/**
 * Records a stock movement (spec module 9): entry, exit or stock count. The stock never changes in
 * any other way, so the history always explains it. The server refuses a stock below 0.
 */
export function StockMovementDialog({
  productId,
  open,
  onOpenChange,
  preset,
}: {
  productId: number
  open: boolean
  onOpenChange: (open: boolean) => void
  preset?: StockMovementPreset
}) {
  return (
    <Dialog open={open} onOpenChange={onOpenChange}>
      <DialogContent>
        {open ? (
          <MovementBody
            productId={productId}
            preset={preset}
            onClose={() => onOpenChange(false)}
          />
        ) : null}
      </DialogContent>
    </Dialog>
  )
}

function MovementBody({
  productId,
  preset,
  onClose,
}: {
  productId: number
  preset?: StockMovementPreset
  onClose: () => void
}) {
  const product = useProduct(productId)

  if (!product.data) {
    return (
      <>
        <DialogHeader>
          <DialogTitle>Mouvement de stock</DialogTitle>
          <DialogDescription className="sr-only">
            Chargement du produit
          </DialogDescription>
        </DialogHeader>
        {product.isError ? (
          <FormAlert>{product.error.message}</FormAlert>
        ) : (
          <p
            role="status"
            className="text-muted-foreground flex items-center gap-2 text-sm"
          >
            <Loader2 className="size-4 animate-spin" aria-hidden />
            Chargement…
          </p>
        )}
      </>
    )
  }

  return (
    <MovementForm product={product.data} preset={preset} onClose={onClose} />
  )
}

function MovementForm({
  product,
  preset,
  onClose,
}: {
  product: ProductDetails
  preset?: StockMovementPreset
  onClose: () => void
}) {
  const record = useRecordStockMovement(product.id)
  const [formError, setFormError] = useState<string | null>(null)
  const hasVariants = product.variants.length > 0

  const {
    register,
    handleSubmit,
    setError,
    control,
    formState: { errors },
  } = useForm<MovementForm>({
    resolver: zodResolver(schema),
    defaultValues: {
      type: preset?.type ?? 'In',
      variantId:
        preset?.variantId != null
          ? String(preset.variantId)
          : product.variants.length === 1
            ? String(product.variants[0].id)
            : '',
      quantity: '',
      reason: '',
      reference: '',
    },
  })

  const [type, variantId, quantityText] = useWatch({
    control,
    name: ['type', 'variantId', 'quantity'],
  })
  const variant = product.variants.find((v) => String(v.id) === variantId)
  const current = hasVariants ? variant?.stockQuantity : product.stockQuantity
  const quantity = /^\d+$/.test(quantityText.trim())
    ? Number(quantityText)
    : null
  const after =
    current === undefined || quantity === null
      ? null
      : type === 'In'
        ? current + quantity
        : type === 'Out'
          ? current - quantity
          : quantity

  const onSubmit = handleSubmit(async (values) => {
    setFormError(null)
    if (hasVariants && !variant) {
      setError('variantId', {
        message: 'Choisissez la variante dont le stock change.',
      })
      return
    }
    const amount = Number(values.quantity)
    // Same checks as the server, to answer at once (the server checks again, at the moment of saving).
    if (current !== undefined && values.type === 'Out' && amount > current) {
      setError('quantity', {
        message: `Stock insuffisant : il reste ${current} unité(s).`,
      })
      return
    }
    if (
      current !== undefined &&
      values.type === 'Adjustment' &&
      amount === current
    ) {
      setError('quantity', {
        message: `Le stock est déjà de ${current} : aucun changement à enregistrer.`,
      })
      return
    }

    try {
      await record.mutateAsync({
        type: values.type,
        quantity: amount,
        variantId: variant?.id ?? null,
        reason: values.reason.trim() || null,
        reference: values.reference.trim() || null,
      })
      toast.success('Mouvement de stock enregistré.')
      onClose()
    } catch (error) {
      setFormError(
        applyServerErrors(error, setError, [
          'type',
          'quantity',
          'reason',
          'reference',
        ])
      )
    }
  })

  return (
    <>
      <DialogHeader>
        <DialogTitle>Mouvement de stock</DialogTitle>
        <DialogDescription>{product.name}</DialogDescription>
      </DialogHeader>
      <form
        onSubmit={(event) => {
          // The dialog is shown over the product form: React would pass this submit on to it.
          event.stopPropagation()
          void onSubmit(event)
        }}
        noValidate
        className="space-y-4"
      >
        {formError ? <FormAlert>{formError}</FormAlert> : null}

        <fieldset className="space-y-2">
          <legend className="text-sm font-medium">Type de mouvement</legend>
          <div className="bg-muted grid grid-cols-3 gap-1 rounded-lg p-1">
            {(['In', 'Out', 'Adjustment'] as const).map((value) => (
              <label
                key={value}
                className={cn(
                  'has-focus-visible:ring-ring/50 cursor-pointer rounded-md px-2 py-1.5 text-center text-sm font-medium has-focus-visible:ring-3',
                  type === value
                    ? 'text-foreground bg-white shadow-sm'
                    : 'text-muted-foreground hover:text-foreground'
                )}
              >
                <input
                  type="radio"
                  value={value}
                  className="sr-only"
                  {...register('type')}
                />
                {movementTypeLabels[value]}
              </label>
            ))}
          </div>
          <p className="text-muted-foreground text-sm">{typeHelp[type]}</p>
        </fieldset>

        {hasVariants ? (
          <SelectField
            label="Variante"
            error={errors.variantId?.message}
            {...register('variantId')}
          >
            <option value="">Choisissez une variante</option>
            {product.variants.map((v) => (
              <option key={v.id} value={v.id}>
                {v.label} — {v.stockQuantity} en stock
              </option>
            ))}
          </SelectField>
        ) : null}

        <TextField
          label={quantityLabels[type]}
          inputMode="numeric"
          autoFocus
          error={errors.quantity?.message}
          {...register('quantity')}
        />

        {current !== undefined ? (
          <p
            className="bg-muted/60 flex items-center gap-2 rounded-lg px-3 py-2 text-sm"
            aria-live="polite"
          >
            Stock actuel <strong className="tabular-nums">{current}</strong>
            {after !== null ? (
              <>
                <ArrowRight
                  className="text-muted-foreground size-4"
                  aria-hidden
                />
                après{' '}
                <strong
                  className={cn(
                    'tabular-nums',
                    after < 0 && 'text-destructive'
                  )}
                >
                  {after}
                </strong>
              </>
            ) : null}
          </p>
        ) : null}

        <TextField
          label={type === 'In' ? 'Motif (facultatif)' : 'Motif'}
          list="stock-reasons"
          maxLength={300}
          placeholder={type === 'Adjustment' ? 'Inventaire mensuel' : undefined}
          error={errors.reason?.message}
          {...register('reason')}
        />
        <datalist id="stock-reasons">
          {(type === 'Out'
            ? ['Casse', 'Perte', 'Vol', 'Échantillon', 'Retour fournisseur']
            : type === 'In'
              ? ['Réception fournisseur', 'Retour client']
              : ['Inventaire', 'Correction de saisie']
          ).map((reason) => (
            <option key={reason} value={reason} />
          ))}
        </datalist>
        <TextField
          label="Référence (facultatif)"
          maxLength={100}
          placeholder="Bon de livraison, n° de facture…"
          error={errors.reference?.message}
          {...register('reference')}
        />

        <DialogFooter className="pt-2">
          <Button
            type="button"
            variant="outline"
            size="lg"
            onClick={onClose}
            disabled={record.isPending}
          >
            Annuler
          </Button>
          <SubmitButton loading={record.isPending} className="w-auto px-4">
            Enregistrer
          </SubmitButton>
        </DialogFooter>
      </form>
    </>
  )
}

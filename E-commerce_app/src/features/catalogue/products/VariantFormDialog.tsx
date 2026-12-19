import { useState } from 'react'
import { useForm } from 'react-hook-form'
import { zodResolver } from '@hookform/resolvers/zod'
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
import { FormAlert } from '@/components/shared/FormAlert'
import { SubmitButton } from '@/components/shared/SubmitButton'
import { applyServerErrors } from '@/lib/form-errors'
import { amountToText, parseAmount } from '@/lib/money'
import type { Variant } from './products-api'
import { useVariantMutations, type VariantFields } from './variants-api'

const option = z.string().max(50, 'Chaque option fait au plus 50 caractères.')

const schema = z
  .object({
    size: option,
    color: option,
    material: option,
    sku: z
      .string()
      .trim()
      .min(1, 'La référence (SKU) est obligatoire.')
      .max(64, 'La référence est trop longue (64 caractères maximum).')
      .regex(
        /^[A-Za-z0-9][A-Za-z0-9._-]*$/,
        'La référence ne peut contenir que des lettres, chiffres, points, tirets et tirets bas.'
      ),
    price: z.string(),
    initialStock: z.string(),
  })
  .superRefine((values, ctx) => {
    if (![values.size, values.color, values.material].some((v) => v.trim())) {
      ctx.addIssue({
        code: 'custom',
        path: ['size'],
        message: 'Indiquez au moins une taille, une couleur ou une matière.',
      })
    }
    const price = parseAmount(values.price)
    if (price !== null && (Number.isNaN(price) || price <= 0)) {
      ctx.addIssue({
        code: 'custom',
        path: ['price'],
        message:
          'Prix invalide : un montant supérieur à 0 (exemple : 99,900), ou vide.',
      })
    }
    const stock = values.initialStock.trim()
    if (stock !== '' && (!/^\d+$/.test(stock) || Number(stock) > 1_000_000)) {
      ctx.addIssue({
        code: 'custom',
        path: ['initialStock'],
        message:
          'Le stock initial doit être un nombre entier entre 0 et 1 000 000.',
      })
    }
  })

type VariantForm = z.infer<typeof schema>

export type VariantDialogState =
  { mode: 'create' } | { mode: 'edit'; variant: Variant }

/** Create or edit a variant (size / colour / material, its own reference, price and stock). */
export function VariantFormDialog({
  productId,
  takeOverStock,
  state,
  onClose,
}: {
  productId: number
  /** Units the product has without variant: the FIRST variant takes them over. */
  takeOverStock: number
  state: VariantDialogState | null
  onClose: () => void
}) {
  return (
    <Dialog open={state !== null} onOpenChange={(open) => !open && onClose()}>
      <DialogContent>
        {state ? (
          <VariantFormBody
            key={state.mode === 'edit' ? `edit-${state.variant.id}` : 'create'}
            productId={productId}
            takeOverStock={state.mode === 'create' ? takeOverStock : 0}
            state={state}
            onClose={onClose}
          />
        ) : null}
      </DialogContent>
    </Dialog>
  )
}

function VariantFormBody({
  productId,
  takeOverStock,
  state,
  onClose,
}: {
  productId: number
  takeOverStock: number
  state: VariantDialogState
  onClose: () => void
}) {
  const { create, update } = useVariantMutations(productId)
  const [formError, setFormError] = useState<string | null>(null)
  const editing = state.mode === 'edit' ? state.variant : null

  const {
    register,
    handleSubmit,
    setError,
    formState: { errors },
  } = useForm<VariantForm>({
    resolver: zodResolver(schema),
    defaultValues: {
      size: editing?.size ?? '',
      color: editing?.color ?? '',
      material: editing?.material ?? '',
      sku: editing?.sku ?? '',
      price: amountToText(editing?.price),
      initialStock: '0',
    },
  })

  const pending = create.isPending || update.isPending

  const onSubmit = handleSubmit(async (values) => {
    setFormError(null)
    const text = (value: string) => (value.trim() === '' ? null : value.trim())
    const fields: VariantFields = {
      size: text(values.size),
      color: text(values.color),
      material: text(values.material),
      sku: values.sku.trim(),
      price: parseAmount(values.price),
    }
    try {
      if (editing) {
        await update.mutateAsync({ id: editing.id, input: fields })
        toast.success('Variante modifiée.')
      } else {
        await create.mutateAsync({
          ...fields,
          initialStock: Number(values.initialStock.trim() || '0'),
        })
        toast.success('Variante ajoutée.')
      }
      onClose()
    } catch (error) {
      // "options" (same size/colour/material twice) has no single field: it is shown above the form.
      setFormError(
        applyServerErrors(error, setError, [
          'size',
          'color',
          'material',
          'sku',
          'price',
          'initialStock',
        ])
      )
    }
  })

  return (
    <>
      <DialogHeader>
        <DialogTitle>
          {editing ? 'Modifier la variante' : 'Nouvelle variante'}
        </DialogTitle>
        <DialogDescription>
          Remplissez au moins une option. Chaque variante a sa propre référence
          et son propre stock.
        </DialogDescription>
      </DialogHeader>
      <form onSubmit={onSubmit} noValidate className="space-y-4">
        {formError ? <FormAlert>{formError}</FormAlert> : null}
        {takeOverStock > 0 ? (
          <FormAlert variant="info">
            Les {takeOverStock} unité(s) déjà en stock seront attribuées à cette
            première variante. Les variantes suivantes auront leur propre stock.
          </FormAlert>
        ) : null}
        <div className="grid gap-4 sm:grid-cols-3">
          <TextField
            label="Taille"
            placeholder="M"
            maxLength={50}
            autoFocus
            error={errors.size?.message}
            {...register('size')}
          />
          <TextField
            label="Couleur"
            placeholder="Rouge"
            maxLength={50}
            error={errors.color?.message}
            {...register('color')}
          />
          <TextField
            label="Matière"
            placeholder="Coton"
            maxLength={50}
            error={errors.material?.message}
            {...register('material')}
          />
        </div>
        <TextField
          label="Référence (SKU)"
          maxLength={64}
          hint="Unique dans votre boutique (produits et variantes)."
          error={errors.sku?.message}
          {...register('sku')}
        />
        <div className="grid gap-4 sm:grid-cols-2">
          <TextField
            label="Prix spécifique (DT)"
            inputMode="decimal"
            hint="Vide = prix du produit."
            error={errors.price?.message}
            {...register('price')}
          />
          {editing || takeOverStock > 0 ? null : (
            <TextField
              label="Stock initial"
              inputMode="numeric"
              error={errors.initialStock?.message}
              {...register('initialStock')}
            />
          )}
        </div>
        <DialogFooter className="pt-2">
          <Button
            type="button"
            variant="outline"
            size="lg"
            onClick={onClose}
            disabled={pending}
          >
            Annuler
          </Button>
          <SubmitButton loading={pending} className="w-auto px-4">
            {editing ? 'Enregistrer' : 'Ajouter la variante'}
          </SubmitButton>
        </DialogFooter>
      </form>
    </>
  )
}

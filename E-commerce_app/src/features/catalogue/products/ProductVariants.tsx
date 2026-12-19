import { useState } from 'react'
import { Pencil, Plus, Trash2 } from 'lucide-react'
import { toast } from 'sonner'
import { Button } from '@/components/ui/button'
import { FormAlert } from '@/components/shared/FormAlert'
import { StatusPill } from '@/components/shared/StatusPill'
import { ConfirmDialog } from '@/components/shared/ConfirmDialog'
import { formatPrice } from '@/lib/money'
import type { ProductDetails, Variant } from './products-api'
import { stockLevelLabels, stockLevelTones } from './product-labels'
import { useVariantMutations } from './variants-api'
import { VariantFormDialog, type VariantDialogState } from './VariantFormDialog'

/**
 * Variants of a product (US-015): sizes, colours, materials. When a product has variants, its
 * stock is followed per variant and the product's stock is their total.
 */
export function ProductVariants({
  product,
  canWrite,
}: {
  product: ProductDetails
  canWrite: boolean
}) {
  const { remove } = useVariantMutations(product.id)
  const [dialog, setDialog] = useState<VariantDialogState | null>(null)
  const [toDelete, setToDelete] = useState<Variant | null>(null)
  const variants = product.variants

  function askDelete(variant: Variant) {
    if (variant.stockQuantity > 0) {
      toast.error(
        `La variante « ${variant.label} » a encore ${variant.stockQuantity} unité(s) en stock : sortez-les d'abord du stock (mouvement de sortie ou inventaire).`
      )
      return
    }
    setToDelete(variant)
  }

  async function confirmDelete() {
    if (!toDelete) return
    try {
      await remove.mutateAsync(toDelete.id)
      toast.success('Variante supprimée.')
    } catch (error) {
      toast.error(
        error instanceof Error ? error.message : 'Suppression impossible.'
      )
    } finally {
      setToDelete(null)
    }
  }

  return (
    <div className="space-y-4 rounded-2xl bg-white p-5 shadow-sm md:p-6">
      <div className="flex flex-wrap items-start justify-between gap-3">
        <div className="space-y-1">
          <h2 className="text-base font-semibold">Variantes</h2>
          <p className="text-muted-foreground text-sm">
            Tailles, couleurs ou matières, chacune avec sa référence et son
            stock.
          </p>
        </div>
        {canWrite ? (
          <Button
            variant="outline"
            size="lg"
            onClick={() => setDialog({ mode: 'create' })}
          >
            <Plus aria-hidden />
            Ajouter une variante
          </Button>
        ) : null}
      </div>

      {canWrite && variants.length === 0 && product.stockQuantity > 0 ? (
        <FormAlert variant="info">
          Ce produit a {product.stockQuantity} unité(s) en stock. Si vous
          ajoutez des variantes, la première reprendra ce stock ; le stock sera
          ensuite suivi par variante.
        </FormAlert>
      ) : null}

      {variants.length === 0 ? (
        <p className="text-muted-foreground py-4 text-center text-sm">
          Aucune variante : le produit est vendu tel quel.
        </p>
      ) : (
        <div className="overflow-x-auto">
          <table className="w-full text-sm">
            <thead>
              <tr className="text-muted-foreground border-b text-left">
                <th scope="col" className="pb-3 font-medium">
                  Variante
                </th>
                <th
                  scope="col"
                  className="hidden pb-3 font-medium sm:table-cell"
                >
                  Référence
                </th>
                <th scope="col" className="pb-3 text-right font-medium">
                  Prix
                </th>
                <th scope="col" className="pb-3 text-center font-medium">
                  Stock
                </th>
                {canWrite ? (
                  <th scope="col" className="pb-3">
                    <span className="sr-only">Actions</span>
                  </th>
                ) : null}
              </tr>
            </thead>
            <tbody>
              {variants.map((variant) => (
                <tr key={variant.id} className="border-b last:border-b-0">
                  <td className="py-3 font-semibold">{variant.label}</td>
                  <td className="text-muted-foreground hidden py-3 sm:table-cell">
                    {variant.sku}
                  </td>
                  <td className="py-3 text-right whitespace-nowrap tabular-nums">
                    {formatPrice(variant.effectivePrice)}
                    {variant.price === null ? (
                      <span className="text-muted-foreground block text-xs">
                        prix du produit
                      </span>
                    ) : null}
                  </td>
                  <td className="py-3 text-center">
                    <div className="flex flex-col items-center gap-1">
                      <span className="font-semibold tabular-nums">
                        {variant.stockQuantity}
                      </span>
                      <StatusPill tone={stockLevelTones[variant.stockLevel]}>
                        {stockLevelLabels[variant.stockLevel]}
                      </StatusPill>
                    </div>
                  </td>
                  {canWrite ? (
                    <td className="py-3 pl-2">
                      <div className="flex justify-end gap-1">
                        <Button
                          variant="ghost"
                          size="icon"
                          aria-label={`Modifier la variante ${variant.label}`}
                          title="Modifier"
                          onClick={() => setDialog({ mode: 'edit', variant })}
                        >
                          <Pencil aria-hidden />
                        </Button>
                        <Button
                          variant="ghost"
                          size="icon"
                          className="hover:text-destructive"
                          aria-label={`Supprimer la variante ${variant.label}`}
                          title="Supprimer"
                          onClick={() => askDelete(variant)}
                        >
                          <Trash2 aria-hidden />
                        </Button>
                      </div>
                    </td>
                  ) : null}
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}

      <VariantFormDialog
        productId={product.id}
        takeOverStock={variants.length === 0 ? product.stockQuantity : 0}
        state={dialog}
        onClose={() => setDialog(null)}
      />
      <ConfirmDialog
        open={toDelete !== null}
        onOpenChange={(open) => !open && setToDelete(null)}
        title="Supprimer la variante ?"
        description={
          toDelete ? `« ${toDelete.label} » sera supprimée définitivement.` : ''
        }
        confirmLabel="Supprimer"
        destructive
        pending={remove.isPending}
        onConfirm={confirmDelete}
      />
    </div>
  )
}

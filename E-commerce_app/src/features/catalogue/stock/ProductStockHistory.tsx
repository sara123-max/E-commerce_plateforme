import { useState } from 'react'
import { ArrowLeftRight, History, Loader2 } from 'lucide-react'
import { Button } from '@/components/ui/button'
import { FormAlert } from '@/components/shared/FormAlert'
import { Pagination } from '@/components/shared/Pagination'
import { StatusPill } from '@/components/shared/StatusPill'
import { useCan } from '@/features/auth/session/use-can'
import { Permissions } from '@/lib/permissions'
import { cn } from '@/lib/utils'
import type { ProductDetails } from '../products/products-api'
import { useStockMovements, type StockMovementType } from './stock-api'
import {
  formatDateTime,
  movementTypeLabels,
  movementTypeTones,
  signed,
} from './stock-labels'
import {
  StockMovementDialog,
  type StockMovementPreset,
} from './StockMovementDialog'

const PAGE_SIZE = 10

/** "Mouvement de stock" button with its dialog (only for roles with inventory.manage). */
export function StockMovementButton({
  productId,
  preset,
  label = 'Mouvement de stock',
  variant = 'outline',
  className,
}: {
  productId: number
  preset?: StockMovementPreset
  label?: string
  variant?: 'outline' | 'default'
  className?: string
}) {
  const canManage = useCan(Permissions.InventoryManage)
  const [open, setOpen] = useState(false)
  if (!canManage) return null

  return (
    <>
      <Button
        // "button", not "submit": this button also sits inside the product form.
        type="button"
        variant={variant}
        size="lg"
        className={className}
        onClick={() => setOpen(true)}
      >
        <ArrowLeftRight aria-hidden />
        {label}
      </Button>
      <StockMovementDialog
        productId={productId}
        open={open}
        onOpenChange={setOpen}
        preset={preset}
      />
    </>
  )
}

/** Stock history of a product (US-035): newest first, filters by variant and type, pages of 10. */
export function ProductStockHistory({ product }: { product: ProductDetails }) {
  const [page, setPage] = useState(1)
  const [variantId, setVariantId] = useState<number | undefined>()
  const [type, setType] = useState<StockMovementType | undefined>()
  const movements = useStockMovements(product.id, {
    page,
    pageSize: PAGE_SIZE,
    variantId,
    type,
  })
  const data = movements.data
  const selectClass =
    'border-input focus-visible:border-ring focus-visible:ring-ring/50 h-9 rounded-lg border bg-white px-2.5 text-sm outline-none focus-visible:ring-3'

  return (
    <div className="space-y-4 rounded-2xl bg-white p-5 shadow-sm md:p-6">
      <div className="flex flex-wrap items-start justify-between gap-3">
        <div className="space-y-1">
          <h2 className="text-base font-semibold">Historique du stock</h2>
          <p className="text-muted-foreground text-sm">
            Chaque entrée, sortie ou inventaire, avec son auteur.
          </p>
        </div>
        <StockMovementButton productId={product.id} />
      </div>

      <div className="flex flex-wrap gap-2">
        {product.variants.length > 0 ? (
          <select
            aria-label="Filtrer par variante"
            className={selectClass}
            value={variantId ?? ''}
            onChange={(event) => {
              setVariantId(
                event.target.value ? Number(event.target.value) : undefined
              )
              setPage(1)
            }}
          >
            <option value="">Toutes les variantes</option>
            {product.variants.map((v) => (
              <option key={v.id} value={v.id}>
                {v.label}
              </option>
            ))}
          </select>
        ) : null}
        <select
          aria-label="Filtrer par type"
          className={selectClass}
          value={type ?? ''}
          onChange={(event) => {
            setType(
              (event.target.value || undefined) as StockMovementType | undefined
            )
            setPage(1)
          }}
        >
          <option value="">Tous les mouvements</option>
          {(['In', 'Out', 'Adjustment'] as const).map((value) => (
            <option key={value} value={value}>
              {movementTypeLabels[value]}
            </option>
          ))}
        </select>
      </div>

      {movements.isPending ? (
        <p
          role="status"
          className="text-muted-foreground flex items-center justify-center gap-2 py-8 text-sm"
        >
          <Loader2 className="size-4 animate-spin" aria-hidden />
          Chargement de l'historique…
        </p>
      ) : movements.isError ? (
        <FormAlert>{movements.error.message}</FormAlert>
      ) : data && data.items.length === 0 ? (
        <p className="text-muted-foreground flex flex-col items-center gap-2 py-8 text-center text-sm">
          <History className="size-6" aria-hidden />
          Aucun mouvement{type || variantId ? ' pour ces filtres' : ''}.
        </p>
      ) : data ? (
        <>
          <div
            className={cn(
              'overflow-x-auto',
              movements.isPlaceholderData && 'opacity-60'
            )}
          >
            <table className="w-full text-sm">
              <thead>
                <tr className="text-muted-foreground border-b text-left">
                  <th scope="col" className="pb-3 font-medium">
                    Date
                  </th>
                  <th scope="col" className="pb-3 font-medium">
                    Mouvement
                  </th>
                  <th scope="col" className="pb-3 text-right font-medium">
                    Quantité
                  </th>
                  <th scope="col" className="pb-3 text-right font-medium">
                    Stock après
                  </th>
                  <th
                    scope="col"
                    className="hidden pb-3 pl-4 font-medium md:table-cell"
                  >
                    Motif
                  </th>
                  <th
                    scope="col"
                    className="hidden pb-3 font-medium lg:table-cell"
                  >
                    Par
                  </th>
                </tr>
              </thead>
              <tbody>
                {data.items.map((movement) => (
                  <tr
                    key={movement.id}
                    className="border-b align-top last:border-b-0"
                  >
                    <td className="text-muted-foreground py-3 pr-3 whitespace-nowrap">
                      {formatDateTime(movement.created)}
                    </td>
                    <td className="py-3 pr-3">
                      <StatusPill tone={movementTypeTones[movement.type]}>
                        {movementTypeLabels[movement.type]}
                      </StatusPill>
                      {movement.variantLabel ? (
                        <span className="text-muted-foreground mt-1 block text-xs">
                          {movement.variantLabel}
                        </span>
                      ) : null}
                    </td>
                    <td
                      className={cn(
                        'py-3 text-right font-semibold tabular-nums',
                        movement.quantity > 0
                          ? 'text-[#00866F]'
                          : 'text-[#C4261A]'
                      )}
                    >
                      {signed(movement.quantity)}
                    </td>
                    <td className="py-3 text-right tabular-nums">
                      {movement.stockAfter}
                    </td>
                    <td className="hidden py-3 pl-4 md:table-cell">
                      {movement.reason ?? '—'}
                      {movement.reference ? (
                        <span className="text-muted-foreground block text-xs">
                          Réf. {movement.reference}
                        </span>
                      ) : null}
                    </td>
                    <td className="text-muted-foreground hidden py-3 lg:table-cell">
                      {movement.createdByName ?? '—'}
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
          <Pagination
            page={data.page}
            pageSize={data.pageSize}
            total={data.total}
            totalPages={data.totalPages}
            itemLabel="mouvements"
            onPageChange={setPage}
          />
        </>
      ) : null}
    </div>
  )
}

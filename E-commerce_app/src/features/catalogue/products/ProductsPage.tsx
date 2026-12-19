import { useMemo, useState } from 'react'
import { Link, useSearchParams } from 'react-router'
import {
  ImageOff,
  Loader2,
  Package,
  Pencil,
  Plus,
  RotateCcw,
  Search,
  Trash2,
} from 'lucide-react'
import { toast } from 'sonner'
import { Button } from '@/components/ui/button'
import { FormAlert } from '@/components/shared/FormAlert'
import { PageHeader } from '@/components/shared/PageHeader'
import { Pagination } from '@/components/shared/Pagination'
import { StatusPill } from '@/components/shared/StatusPill'
import { ConfirmDialog } from '@/components/shared/ConfirmDialog'
import { useCan } from '@/features/auth/session/use-can'
import { useDebouncedValue } from '@/hooks/use-debounced-value'
import { Permissions } from '@/lib/permissions'
import { formatPrice } from '@/lib/money'
import { mediaUrl } from '@/lib/media'
import { cn } from '@/lib/utils'
import { useCategories } from '../categories/categories-api'
import {
  buildCategoryTree,
  flattenCategoryTree,
} from '../categories/category-tree'
import {
  useProductMutations,
  useProducts,
  type ProductListItem,
  type ProductListParams,
  type ProductSort,
  type ProductStatus,
  type StockLevel,
} from './products-api'
import {
  sortLabels,
  statusLabels,
  statusTones,
  stockLevelLabels,
  stockLevelTones,
} from './product-labels'

const PAGE_SIZE = 20

/** Filters live in the address (?q=…&status=…) so "back" from a product returns to the same list. */
function readFilters(params: URLSearchParams) {
  const oneOf = <T extends string>(
    value: string | null,
    allowed: readonly T[]
  ) => (allowed.includes(value as T) ? (value as T) : undefined)
  const categoryId = Number(params.get('categoryId'))
  const page = Number(params.get('page'))

  return {
    search: params.get('q') ?? '',
    categoryId:
      Number.isInteger(categoryId) && categoryId > 0 ? categoryId : undefined,
    status: oneOf<ProductStatus>(params.get('status'), ['Active', 'Inactive']),
    stock: oneOf<StockLevel>(params.get('stock'), [
      'InStock',
      'Low',
      'OutOfStock',
    ]),
    sort: oneOf<ProductSort>(params.get('sort'), [
      'Newest',
      'Name',
      'PriceAsc',
      'PriceDesc',
      'StockAsc',
    ]),
    page: Number.isInteger(page) && page > 1 ? page : 1,
  }
}

/** Product list (US-015..017): search, filters, sort, pages; edit and delete. */
export function ProductsPage() {
  const canWrite = useCan(Permissions.ProductsWrite)
  const [params, setParams] = useSearchParams()
  const filters = readFilters(params)
  const search = useDebouncedValue(filters.search.trim())
  const categories = useCategories()
  const { remove } = useProductMutations()
  const [toDelete, setToDelete] = useState<ProductListItem | null>(null)

  const query: ProductListParams = {
    page: filters.page,
    pageSize: PAGE_SIZE,
    search: search || undefined,
    categoryId: filters.categoryId,
    status: filters.status,
    stock: filters.stock,
    sort: filters.sort,
  }
  const products = useProducts(query)

  const categoryOptions = useMemo(
    () => flattenCategoryTree(buildCategoryTree(categories.data ?? [])),
    [categories.data]
  )

  /** Changes one filter; any filter change goes back to page 1. */
  function setFilter(key: string, value: string | undefined) {
    setParams(
      (current) => {
        const next = new URLSearchParams(current)
        if (value) next.set(key, value)
        else next.delete(key)
        if (key !== 'page') next.delete('page')
        return next
      },
      { replace: key === 'q' }
    )
  }

  const hasFilters =
    filters.search !== '' ||
    filters.categoryId !== undefined ||
    filters.status !== undefined ||
    filters.stock !== undefined

  async function confirmDelete() {
    if (!toDelete) return
    try {
      await remove.mutateAsync(toDelete.id)
      toast.success(`« ${toDelete.name} » a été supprimé.`)
    } catch (error) {
      toast.error(
        error instanceof Error ? error.message : 'Suppression impossible.'
      )
    } finally {
      setToDelete(null)
    }
  }

  const page = products.data
  const selectClass =
    'border-input focus-visible:border-ring focus-visible:ring-ring/50 h-9 rounded-lg border bg-white px-2.5 text-sm outline-none focus-visible:ring-3'

  return (
    <section>
      <PageHeader
        title="Produits"
        description={
          page ? `${page.total} produit${page.total > 1 ? 's' : ''}` : undefined
        }
        actions={
          canWrite ? (
            <Button asChild size="lg" className="px-4">
              <Link to="/dashboard/products/new">
                <Plus aria-hidden />
                Nouveau produit
              </Link>
            </Button>
          ) : null
        }
      />

      <div className="rounded-2xl bg-white p-4 shadow-sm md:p-6">
        <div role="search" className="mb-4 flex flex-wrap items-center gap-2">
          <div className="relative min-w-52 flex-1">
            <Search
              className="text-muted-foreground pointer-events-none absolute top-1/2 left-3 size-4 -translate-y-1/2"
              aria-hidden
            />
            <input
              type="search"
              aria-label="Rechercher un produit"
              placeholder="Rechercher par nom ou référence"
              value={filters.search}
              onChange={(event) => setFilter('q', event.target.value)}
              className="bg-muted/60 focus-visible:ring-ring/50 h-9 w-full rounded-full border-0 pr-3 pl-9 text-sm outline-none focus-visible:ring-3"
            />
          </div>
          <select
            aria-label="Catégorie"
            className={selectClass}
            value={filters.categoryId ?? ''}
            onChange={(event) => setFilter('categoryId', event.target.value)}
          >
            <option value="">Toutes les catégories</option>
            {categoryOptions.map((node) => (
              <option key={node.id} value={node.id}>
                {'\u00a0\u00a0'.repeat(node.depth)}
                {node.name}
              </option>
            ))}
          </select>
          <select
            aria-label="Statut"
            className={selectClass}
            value={filters.status ?? ''}
            onChange={(event) => setFilter('status', event.target.value)}
          >
            <option value="">Tous les statuts</option>
            <option value="Active">{statusLabels.Active}</option>
            <option value="Inactive">{statusLabels.Inactive}</option>
          </select>
          <select
            aria-label="Stock"
            className={selectClass}
            value={filters.stock ?? ''}
            onChange={(event) => setFilter('stock', event.target.value)}
          >
            <option value="">Tout le stock</option>
            {(['InStock', 'Low', 'OutOfStock'] as const).map((level) => (
              <option key={level} value={level}>
                {stockLevelLabels[level]}
              </option>
            ))}
          </select>
          <select
            aria-label="Trier par"
            className={selectClass}
            value={filters.sort ?? 'Newest'}
            onChange={(event) =>
              setFilter(
                'sort',
                event.target.value === 'Newest' ? undefined : event.target.value
              )
            }
          >
            {Object.entries(sortLabels).map(([value, label]) => (
              <option key={value} value={value}>
                {label}
              </option>
            ))}
          </select>
          {hasFilters ? (
            <Button
              variant="ghost"
              className="text-destructive hover:text-destructive h-9"
              onClick={() =>
                setParams(filters.sort ? { sort: filters.sort } : {})
              }
            >
              <RotateCcw aria-hidden />
              Réinitialiser
            </Button>
          ) : null}
        </div>

        {products.isPending ? (
          <p
            role="status"
            className="text-muted-foreground flex items-center justify-center gap-2 py-16 text-sm"
          >
            <Loader2 className="size-4 animate-spin" aria-hidden />
            Chargement des produits…
          </p>
        ) : products.isError ? (
          <div className="space-y-3">
            <FormAlert>{products.error.message}</FormAlert>
            <Button variant="outline" onClick={() => products.refetch()}>
              Réessayer
            </Button>
          </div>
        ) : page && page.items.length === 0 ? (
          <div className="flex flex-col items-center gap-3 py-16 text-center">
            <span className="bg-primary/10 text-primary flex size-14 items-center justify-center rounded-2xl">
              <Package className="size-7" aria-hidden />
            </span>
            {hasFilters ? (
              <p className="font-semibold">
                Aucun produit ne correspond à ces filtres.
              </p>
            ) : (
              <>
                <p className="font-semibold">Aucun produit pour l'instant</p>
                <p className="text-muted-foreground max-w-sm text-sm">
                  Ajoutez votre premier produit : nom, référence, prix et stock.
                  Les photos et variantes se gèrent ensuite sur sa fiche.
                </p>
              </>
            )}
          </div>
        ) : page ? (
          <>
            <div
              className={cn(
                'overflow-x-auto transition-opacity',
                products.isPlaceholderData && 'opacity-60'
              )}
            >
              <table className="w-full text-sm">
                <thead>
                  <tr className="text-muted-foreground border-b text-left">
                    <th scope="col" className="pb-3 font-medium">
                      Produit
                    </th>
                    <th
                      scope="col"
                      className="hidden pb-3 font-medium lg:table-cell"
                    >
                      Catégorie
                    </th>
                    <th scope="col" className="pb-3 text-right font-medium">
                      Prix
                    </th>
                    <th
                      scope="col"
                      className="hidden pb-3 text-center font-medium sm:table-cell"
                    >
                      Stock
                    </th>
                    <th
                      scope="col"
                      className="hidden pb-3 text-center font-medium md:table-cell"
                    >
                      Statut
                    </th>
                    {canWrite ? (
                      <th scope="col" className="pb-3">
                        <span className="sr-only">Actions</span>
                      </th>
                    ) : null}
                  </tr>
                </thead>
                <tbody>
                  {page.items.map((product) => (
                    <ProductRow
                      key={product.id}
                      product={product}
                      canWrite={canWrite}
                      onDelete={() => setToDelete(product)}
                    />
                  ))}
                </tbody>
              </table>
            </div>
            <Pagination
              page={page.page}
              pageSize={page.pageSize}
              total={page.total}
              totalPages={page.totalPages}
              itemLabel="produits"
              onPageChange={(next) =>
                setFilter('page', next > 1 ? String(next) : undefined)
              }
            />
          </>
        ) : null}
      </div>

      <ConfirmDialog
        open={toDelete !== null}
        onOpenChange={(open) => !open && setToDelete(null)}
        title="Supprimer le produit ?"
        description={
          toDelete
            ? `« ${toDelete.name} » sera supprimé définitivement, avec ses variantes, ses photos et son historique de stock.`
            : ''
        }
        confirmLabel="Supprimer"
        destructive
        pending={remove.isPending}
        onConfirm={confirmDelete}
      />
    </section>
  )
}

function ProductRow({
  product,
  canWrite,
  onDelete,
}: {
  product: ProductListItem
  canWrite: boolean
  onDelete: () => void
}) {
  const href = `/dashboard/products/${product.id}`

  return (
    <tr className="border-b last:border-b-0">
      <td className="py-3 pr-3">
        <div className="flex items-center gap-3">
          {product.thumbnailUrl ? (
            <img
              src={mediaUrl(product.thumbnailUrl)}
              alt=""
              loading="lazy"
              className="size-11 shrink-0 rounded-lg border object-cover"
            />
          ) : (
            <span className="bg-muted text-muted-foreground flex size-11 shrink-0 items-center justify-center rounded-lg">
              <ImageOff className="size-4" aria-hidden />
            </span>
          )}
          <div className="min-w-0">
            <Link
              to={href}
              className="hover:text-primary block truncate font-semibold"
            >
              {product.name}
            </Link>
            <p className="text-muted-foreground truncate text-xs">
              {product.sku}
              {product.variantCount > 0
                ? ` · ${product.variantCount} variante${product.variantCount > 1 ? 's' : ''}`
                : ''}
            </p>
          </div>
        </div>
      </td>
      <td className="text-muted-foreground hidden py-3 lg:table-cell">
        {product.categoryName ?? '—'}
      </td>
      <td className="py-3 text-right whitespace-nowrap tabular-nums">
        {product.promoPrice !== null ? (
          <>
            <span className="font-semibold">
              {formatPrice(product.promoPrice)}
            </span>
            <span className="text-muted-foreground block text-xs line-through">
              {formatPrice(product.price)}
            </span>
          </>
        ) : (
          <span className="font-semibold">{formatPrice(product.price)}</span>
        )}
      </td>
      <td className="hidden py-3 text-center sm:table-cell">
        <div className="flex flex-col items-center gap-1">
          <span className="font-semibold tabular-nums">
            {product.stockQuantity}
          </span>
          <StatusPill tone={stockLevelTones[product.stockLevel]}>
            {stockLevelLabels[product.stockLevel]}
          </StatusPill>
        </div>
      </td>
      <td className="hidden py-3 text-center md:table-cell">
        <StatusPill tone={statusTones[product.status]}>
          {statusLabels[product.status]}
        </StatusPill>
      </td>
      {canWrite ? (
        <td className="py-3 pl-2">
          <div className="flex justify-end gap-1">
            <Button
              asChild
              variant="ghost"
              size="icon"
              aria-label={`Modifier ${product.name}`}
              title="Modifier"
            >
              <Link to={href}>
                <Pencil aria-hidden />
              </Link>
            </Button>
            <Button
              variant="ghost"
              size="icon"
              // On a phone the product page has the delete button (the row stays readable).
              className="hover:text-destructive hidden sm:inline-flex"
              aria-label={`Supprimer ${product.name}`}
              title="Supprimer"
              onClick={onDelete}
            >
              <Trash2 aria-hidden />
            </Button>
          </div>
        </td>
      ) : null}
    </tr>
  )
}

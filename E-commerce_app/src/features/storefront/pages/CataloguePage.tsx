import { useState, type FormEvent } from 'react'
import { useSearchParams } from 'react-router'
import { SlidersHorizontal, X } from 'lucide-react'
import { Button } from '@/components/ui/button'
import { Pagination } from '@/components/shared/Pagination'
import { cn } from '@/lib/utils'
import { parseAmount } from '@/lib/money'
import { usePublicCategories, usePublicProducts } from '../api/catalogue-api'
import type { PublicCategory, PublicProductFilters } from '../api/types'
import { ProductGrid } from '../components/ProductCard'
import { shopContainer } from '../layout/shop-context'
import {
  filtersFromSearch,
  searchFromFilters,
  SORT_LABELS,
} from './catalogue-filters'

/** Categories in tree order, with their depth (for the indented filter list). */
function categoryRows(categories: PublicCategory[]) {
  const rows: { category: PublicCategory; depth: number }[] = []
  const visit = (parentId: number | null, depth: number) => {
    categories
      .filter((c) => c.parentId === parentId)
      .sort((a, b) => a.name.localeCompare(b.name, 'fr'))
      .forEach((category) => {
        rows.push({ category, depth })
        if (depth < 5) visit(category.id, depth + 1)
      })
  }
  visit(null, 0)
  return rows
}

/**
 * Catalogue (US-041, Figma "Casual"): search, category (with its sub-categories), price, promotions,
 * in stock, sort and pages. The filters live in the address, so a filtered page can be shared.
 */
export function CataloguePage() {
  const [searchParams, setSearchParams] = useSearchParams()
  const filters = filtersFromSearch(searchParams)
  const products = usePublicProducts(filters)
  const categories = usePublicCategories()
  const [filtersOpen, setFiltersOpen] = useState(false)

  const update = (changes: Partial<PublicProductFilters>) => {
    setSearchParams(
      searchFromFilters({ ...filters, page: undefined, ...changes })
    )
  }

  const currentCategory = categories.data?.find(
    (c) => c.id === filters.categoryId
  )
  const title = filters.search
    ? `Résultats pour « ${filters.search} »`
    : (currentCategory?.name ??
      (filters.onSale ? 'Promotions' : 'Tous les produits'))

  return (
    <div className={cn(shopContainer, 'py-8')}>
      <div className="flex gap-8">
        <aside
          className={cn(
            'w-72 shrink-0 rounded-2xl border border-black/10 p-5',
            filtersOpen
              ? 'fixed inset-0 z-40 w-auto overflow-y-auto rounded-none bg-white'
              : 'hidden lg:block lg:self-start'
          )}
          aria-label="Filtres"
        >
          <div className="mb-4 flex items-center justify-between border-b border-black/10 pb-4">
            <h2 className="text-xl font-bold">Filtres</h2>
            <button
              type="button"
              className="lg:hidden"
              onClick={() => setFiltersOpen(false)}
              aria-label="Fermer les filtres"
            >
              <X className="size-5" aria-hidden />
            </button>
          </div>

          <section className="border-b border-black/10 pb-4">
            <h3 className="mb-3 font-bold">Catégories</h3>
            <ul className="space-y-2 text-sm">
              <li>
                <button
                  type="button"
                  onClick={() => update({ categoryId: undefined })}
                  className={cn(
                    !filters.categoryId ? 'font-bold' : 'text-black/60'
                  )}
                >
                  Toutes les catégories
                </button>
              </li>
              {categoryRows(categories.data ?? []).map(
                ({ category, depth }) => (
                  <li key={category.id} style={{ paddingLeft: depth * 12 }}>
                    <button
                      type="button"
                      onClick={() => update({ categoryId: category.id })}
                      aria-pressed={filters.categoryId === category.id}
                      className={cn(
                        'text-left',
                        filters.categoryId === category.id
                          ? 'font-bold'
                          : 'text-black/60 hover:text-black'
                      )}
                    >
                      {category.name}
                    </button>
                  </li>
                )
              )}
            </ul>
          </section>

          <PriceFilter
            key={`${filters.minPrice}-${filters.maxPrice}`}
            min={filters.minPrice}
            max={filters.maxPrice}
            onApply={(minPrice, maxPrice) => update({ minPrice, maxPrice })}
          />

          <section className="space-y-3 pt-4 text-sm">
            <label className="flex items-center gap-2">
              <input
                type="checkbox"
                className="size-4 accent-black"
                checked={filters.onSale === true}
                onChange={(e) =>
                  update({ onSale: e.target.checked || undefined })
                }
              />
              En promotion
            </label>
            <label className="flex items-center gap-2">
              <input
                type="checkbox"
                className="size-4 accent-black"
                checked={filters.inStock === true}
                onChange={(e) =>
                  update({ inStock: e.target.checked || undefined })
                }
              />
              Disponible uniquement
            </label>
          </section>

          <Button
            type="button"
            className="mt-6 h-11 w-full rounded-full bg-black text-white lg:hidden"
            onClick={() => setFiltersOpen(false)}
          >
            Voir les produits
          </Button>
        </aside>

        <section className="min-w-0 flex-1">
          <div className="mb-6 flex flex-wrap items-end justify-between gap-3">
            <div>
              <h1 className="text-2xl font-bold md:text-3xl">{title}</h1>
              {products.data ? (
                <p className="mt-1 text-sm text-black/60">
                  {products.data.total} produit
                  {products.data.total > 1 ? 's' : ''}
                </p>
              ) : null}
            </div>
            <div className="flex items-center gap-3">
              <Button
                type="button"
                variant="outline"
                className="rounded-full lg:hidden"
                onClick={() => setFiltersOpen(true)}
              >
                <SlidersHorizontal aria-hidden />
                Filtres
              </Button>
              <label className="flex items-center gap-2 text-sm text-black/60">
                Trier par
                <select
                  value={filters.sort ?? 'Newest'}
                  onChange={(e) =>
                    update({
                      sort: e.target.value as PublicProductFilters['sort'],
                    })
                  }
                  className="rounded-lg border border-black/10 bg-white px-2 py-1.5 font-medium text-black"
                >
                  {Object.entries(SORT_LABELS).map(([value, label]) => (
                    <option key={value} value={value}>
                      {label}
                    </option>
                  ))}
                </select>
              </label>
            </div>
          </div>

          {products.isPending ? (
            <p className="py-16 text-center text-black/60">Chargement…</p>
          ) : products.isError ? (
            <p role="alert" className="py-16 text-center text-black/60">
              {products.error.message}
            </p>
          ) : products.data.items.length === 0 ? (
            <div className="py-16 text-center">
              <p className="font-bold">
                Aucun produit ne correspond à votre recherche.
              </p>
              <button
                type="button"
                className="mt-3 text-sm underline"
                onClick={() => setSearchParams(new URLSearchParams())}
              >
                Effacer les filtres
              </button>
            </div>
          ) : (
            <>
              <ProductGrid products={products.data.items} />
              <div className="mt-10 border-t border-black/10">
                <Pagination
                  page={products.data.page}
                  pageSize={products.data.pageSize}
                  total={products.data.total}
                  totalPages={products.data.totalPages}
                  itemLabel="produits"
                  onPageChange={(page) =>
                    setSearchParams(searchFromFilters({ ...filters, page }))
                  }
                />
              </div>
            </>
          )}
        </section>
      </div>
    </div>
  )
}

function PriceFilter({
  min,
  max,
  onApply,
}: {
  min?: number
  max?: number
  onApply: (min?: number, max?: number) => void
}) {
  const [minText, setMinText] = useState(min?.toString() ?? '')
  const [maxText, setMaxText] = useState(max?.toString() ?? '')
  const [error, setError] = useState<string | null>(null)

  const submit = (event: FormEvent) => {
    event.preventDefault()
    const minValue = parseAmount(minText)
    const maxValue = parseAmount(maxText)
    if (Number.isNaN(minValue) || Number.isNaN(maxValue)) {
      setError('Indiquez des montants valides.')
      return
    }
    if (minValue !== null && maxValue !== null && maxValue < minValue) {
      setError('Le prix maximum doit être supérieur au prix minimum.')
      return
    }
    setError(null)
    onApply(minValue ?? undefined, maxValue ?? undefined)
  }

  return (
    <form onSubmit={submit} className="border-b border-black/10 py-4">
      <h3 className="mb-3 font-bold">Prix (DT)</h3>
      <div className="flex items-center gap-2">
        <input
          inputMode="decimal"
          aria-label="Prix minimum"
          placeholder="Min"
          value={minText}
          onChange={(e) => setMinText(e.target.value)}
          className="h-9 w-full rounded-lg border border-black/10 px-3 text-sm"
        />
        <span aria-hidden>–</span>
        <input
          inputMode="decimal"
          aria-label="Prix maximum"
          placeholder="Max"
          value={maxText}
          onChange={(e) => setMaxText(e.target.value)}
          className="h-9 w-full rounded-lg border border-black/10 px-3 text-sm"
        />
      </div>
      {error ? (
        <p role="alert" className="text-destructive mt-2 text-xs">
          {error}
        </p>
      ) : null}
      <Button
        type="submit"
        variant="outline"
        className="mt-3 w-full rounded-full"
      >
        Appliquer
      </Button>
    </form>
  )
}

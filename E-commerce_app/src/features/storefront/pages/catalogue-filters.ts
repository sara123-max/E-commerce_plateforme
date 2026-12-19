import type { PublicProductFilters, PublicProductSort } from '../api/types'

const SORTS: PublicProductSort[] = ['Newest', 'PriceAsc', 'PriceDesc', 'Name']

export const SORT_LABELS: Record<PublicProductSort, string> = {
  Newest: 'Nouveautés',
  PriceAsc: 'Prix croissant',
  PriceDesc: 'Prix décroissant',
  Name: 'Nom (A → Z)',
}

export const CATALOGUE_PAGE_SIZE = 12

function positiveInt(value: string | null): number | undefined {
  if (!value) return undefined
  const n = Number(value)
  return Number.isInteger(n) && n > 0 ? n : undefined
}

function amount(value: string | null): number | undefined {
  if (!value) return undefined
  const n = Number(value)
  return Number.isFinite(n) && n >= 0 ? n : undefined
}

/** Reads the catalogue filters from the address (bad values are ignored, never sent). */
export function filtersFromSearch(
  params: URLSearchParams
): PublicProductFilters {
  const sort = params.get('sort') as PublicProductSort | null
  const search = params.get('search')?.trim().slice(0, 100)

  return {
    page: positiveInt(params.get('page')),
    pageSize: CATALOGUE_PAGE_SIZE,
    search: search || undefined,
    categoryId: positiveInt(params.get('categoryId')),
    minPrice: amount(params.get('minPrice')),
    maxPrice: amount(params.get('maxPrice')),
    onSale: params.get('onSale') === 'true' || undefined,
    inStock: params.get('inStock') === 'true' || undefined,
    sort: sort && SORTS.includes(sort) ? sort : undefined,
  }
}

/** Writes the filters back to the address (page size is not part of it). */
export function searchFromFilters(
  filters: PublicProductFilters
): URLSearchParams {
  const params = new URLSearchParams()
  const { pageSize: _pageSize, ...rest } = filters
  void _pageSize
  for (const [key, value] of Object.entries(rest)) {
    if (value === undefined || value === false || value === '') continue
    if (key === 'page' && value === 1) continue
    params.set(key, String(value))
  }
  return params
}

import { keepPreviousData, useQuery } from '@tanstack/react-query'
import type { PagedResult } from '@/types/api'
import { getCurrentShop } from '../shop'
import { storefrontClient } from './client'
import type {
  PublicCategory,
  PublicDeliveryMethod,
  PublicHomepage,
  PublicProduct,
  PublicProductFilters,
  PublicProductListItem,
  StorefrontInfo,
} from './types'

export function productsQueryString(filters: PublicProductFilters): string {
  const params = new URLSearchParams()
  for (const [key, value] of Object.entries(filters)) {
    if (
      value !== undefined &&
      value !== null &&
      value !== '' &&
      value !== false
    ) {
      params.set(key, String(value))
    }
  }
  const text = params.toString()
  return text ? `?${text}` : ''
}

export const storefrontCatalogueApi = {
  info: () => storefrontClient.get<StorefrontInfo>('/storefront'),
  homepage: () => storefrontClient.get<PublicHomepage>('/storefront/homepage'),
  categories: () =>
    storefrontClient.get<PublicCategory[]>('/storefront/categories'),
  products: (filters: PublicProductFilters) =>
    storefrontClient.get<PagedResult<PublicProductListItem>>(
      `/storefront/products${productsQueryString(filters)}`
    ),
  product: (id: number) =>
    storefrontClient.get<PublicProduct>(`/storefront/products/${id}`),
  governorates: () =>
    storefrontClient.get<string[]>('/storefront/governorates'),
  deliveryMethods: () =>
    storefrontClient.get<PublicDeliveryMethod[]>(
      '/storefront/delivery-methods'
    ),
}

/** Every storefront cache entry starts with the shop, so two shops never share data. */
export const storefrontKeys = {
  all: () => ['storefront', getCurrentShop()] as const,
  info: () => [...storefrontKeys.all(), 'info'] as const,
  homepage: () => [...storefrontKeys.all(), 'homepage'] as const,
  categories: () => [...storefrontKeys.all(), 'categories'] as const,
  products: (filters: PublicProductFilters) =>
    [...storefrontKeys.all(), 'products', filters] as const,
  product: (id: number) => [...storefrontKeys.all(), 'product', id] as const,
  governorates: () => [...storefrontKeys.all(), 'governorates'] as const,
  deliveryMethods: () => [...storefrontKeys.all(), 'delivery-methods'] as const,
}

export function useStorefrontInfo() {
  return useQuery({
    queryKey: storefrontKeys.info(),
    queryFn: storefrontCatalogueApi.info,
    staleTime: 5 * 60_000,
    retry: false,
  })
}

/** The merchant's home page (D55). On an error the automatic page is shown (see ShopHomePage). */
export function usePublicHomepage() {
  return useQuery({
    queryKey: storefrontKeys.homepage(),
    queryFn: storefrontCatalogueApi.homepage,
    staleTime: 60_000,
    retry: false,
  })
}

export function usePublicCategories() {
  return useQuery({
    queryKey: storefrontKeys.categories(),
    queryFn: storefrontCatalogueApi.categories,
    staleTime: 5 * 60_000,
  })
}

export function usePublicProducts(filters: PublicProductFilters) {
  return useQuery({
    queryKey: storefrontKeys.products(filters),
    queryFn: () => storefrontCatalogueApi.products(filters),
    placeholderData: keepPreviousData,
  })
}

export function usePublicProduct(id: number) {
  return useQuery({
    queryKey: storefrontKeys.product(id),
    queryFn: () => storefrontCatalogueApi.product(id),
    enabled: Number.isInteger(id) && id > 0,
  })
}

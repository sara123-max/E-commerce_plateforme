import {
  keepPreviousData,
  useMutation,
  useQuery,
  useQueryClient,
} from '@tanstack/react-query'
import { apiClient } from '@/lib/api-client'
import type { PagedResult } from '@/types/api'
import { categoryKeys } from '../categories/categories-api'

/** Mirrors the backend enums (JSON as text). */
export type ProductStatus = 'Active' | 'Inactive'
export type StockLevel = 'InStock' | 'Low' | 'OutOfStock'
export type ProductSort =
  'Newest' | 'Name' | 'PriceAsc' | 'PriceDesc' | 'StockAsc'

export interface ProductListItem {
  id: number
  name: string
  sku: string
  categoryId: number | null
  categoryName: string | null
  price: number
  promoPrice: number | null
  stockQuantity: number
  lowStockThreshold: number
  stockLevel: StockLevel
  status: ProductStatus
  variantCount: number
  /** Thumbnail of the primary image ("/media/…"), null without images. */
  thumbnailUrl: string | null
}

export interface Variant {
  id: number
  size: string | null
  color: string | null
  material: string | null
  label: string
  sku: string
  price: number | null
  effectivePrice: number
  stockQuantity: number
  stockLevel: StockLevel
}

export interface ProductImage {
  id: number
  url: string
  thumbnailUrl: string
  width: number
  height: number
  sizeBytes: number
  fileName: string
  isPrimary: boolean
  sortOrder: number
}

export interface ProductDetails {
  id: number
  name: string
  sku: string
  shortDescription: string | null
  description: string | null
  price: number
  promoPrice: number | null
  /** Null for roles that cannot edit products, even when the product has a cost price (D20). */
  costPrice: number | null
  stockQuantity: number
  lowStockThreshold: number
  stockLevel: StockLevel
  status: ProductStatus
  categoryId: number | null
  categoryName: string | null
  variants: Variant[]
  images: ProductImage[]
  created: string
  lastModified: string
}

export interface ProductListParams {
  page?: number
  pageSize?: number
  search?: string
  categoryId?: number
  status?: ProductStatus
  stock?: StockLevel
  sort?: ProductSort
}

interface ProductFields {
  name: string
  sku: string
  shortDescription: string | null
  description: string | null
  price: number
  promoPrice: number | null
  costPrice: number | null
  lowStockThreshold: number
  categoryId: number | null
  status: ProductStatus
}

/** The stock is only set at creation; afterwards it changes through stock movements. */
export type CreateProductInput = ProductFields & { initialStock: number }
export type UpdateProductInput = ProductFields

function toQuery(params: ProductListParams) {
  const query = new URLSearchParams()
  for (const [key, value] of Object.entries(params)) {
    if (value !== undefined && value !== '') query.set(key, String(value))
  }
  const text = query.toString()
  return text ? `?${text}` : ''
}

export const productsApi = {
  list: (params: ProductListParams) =>
    apiClient.get<PagedResult<ProductListItem>>(`/products${toQuery(params)}`),
  get: (id: number) => apiClient.get<ProductDetails>(`/products/${id}`),
  create: (input: CreateProductInput) =>
    apiClient.post<ProductDetails>('/products', input),
  update: (id: number, input: UpdateProductInput) =>
    apiClient.put<ProductDetails>(`/products/${id}`, input),
  remove: (id: number) => apiClient.delete<void>(`/products/${id}`),
}

export const productKeys = {
  all: ['products'] as const,
  list: (params: ProductListParams) => ['products', 'list', params] as const,
  detail: (id: number) => ['products', 'detail', id] as const,
}

export function useProducts(params: ProductListParams) {
  return useQuery({
    queryKey: productKeys.list(params),
    queryFn: () => productsApi.list(params),
    // The previous page stays on screen while the next one loads (no flicker).
    placeholderData: keepPreviousData,
  })
}

export function useProduct(id: number) {
  return useQuery({
    queryKey: productKeys.detail(id),
    queryFn: () => productsApi.get(id),
  })
}

/** After a change: product lists, the product and category counts are reloaded. */
export function useProductMutations() {
  const queryClient = useQueryClient()
  const refresh = () =>
    Promise.all([
      queryClient.invalidateQueries({ queryKey: productKeys.all }),
      queryClient.invalidateQueries({ queryKey: categoryKeys.all }),
    ])

  return {
    create: useMutation({ mutationFn: productsApi.create, onSuccess: refresh }),
    update: useMutation({
      mutationFn: ({ id, input }: { id: number; input: UpdateProductInput }) =>
        productsApi.update(id, input),
      onSuccess: (product) => {
        queryClient.setQueryData(productKeys.detail(product.id), product)
        return refresh()
      },
    }),
    remove: useMutation({
      mutationFn: productsApi.remove,
      onSuccess: (_, id) => {
        queryClient.removeQueries({ queryKey: productKeys.detail(id) })
        return refresh()
      },
    }),
  }
}

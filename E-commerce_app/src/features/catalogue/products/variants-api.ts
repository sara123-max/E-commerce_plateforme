import { useMutation, useQueryClient } from '@tanstack/react-query'
import { apiClient } from '@/lib/api-client'
import { productKeys, type Variant } from './products-api'

export interface VariantFields {
  size: string | null
  color: string | null
  material: string | null
  sku: string
  /** Null = the product's price (or promotional price). */
  price: number | null
}

export const variantsApi = {
  create: (
    productId: number,
    input: VariantFields & { initialStock: number }
  ) => apiClient.post<Variant>(`/products/${productId}/variants`, input),
  update: (productId: number, variantId: number, input: VariantFields) =>
    apiClient.put<Variant>(
      `/products/${productId}/variants/${variantId}`,
      input
    ),
  remove: (productId: number, variantId: number) =>
    apiClient.delete<void>(`/products/${productId}/variants/${variantId}`),
}

/** A variant changes the product's stock and variant count: product and lists are reloaded. */
export function useVariantMutations(productId: number) {
  const queryClient = useQueryClient()
  const refresh = () =>
    queryClient.invalidateQueries({ queryKey: productKeys.all })

  return {
    create: useMutation({
      mutationFn: (input: VariantFields & { initialStock: number }) =>
        variantsApi.create(productId, input),
      onSuccess: refresh,
    }),
    update: useMutation({
      mutationFn: ({ id, input }: { id: number; input: VariantFields }) =>
        variantsApi.update(productId, id, input),
      onSuccess: refresh,
    }),
    remove: useMutation({
      mutationFn: (variantId: number) =>
        variantsApi.remove(productId, variantId),
      onSuccess: refresh,
    }),
  }
}

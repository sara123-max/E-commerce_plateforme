import { useMutation, useQueryClient } from '@tanstack/react-query'
import { apiClient } from '@/lib/api-client'
import { productKeys, type ProductImage } from './products-api'

/** Same limits as the server (CatalogueRules, D20). Checked here only to answer faster. */
export const IMAGE_RULES = {
  maxImages: 10,
  maxBytes: 5 * 1024 * 1024,
  types: ['image/jpeg', 'image/png'],
} as const

/** French reason why a file cannot be sent, or null when it can (the server checks the content again). */
export function imageFileProblem(file: File): string | null {
  if (!(IMAGE_RULES.types as readonly string[]).includes(file.type)) {
    return `« ${file.name} » : format non accepté (JPG ou PNG uniquement).`
  }
  if (file.size > IMAGE_RULES.maxBytes) {
    return `« ${file.name} » : l'image dépasse 5 Mo.`
  }
  return null
}

export const imagesApi = {
  upload: (productId: number, file: File) => {
    const form = new FormData()
    form.append('file', file, file.name)
    return apiClient.post<ProductImage>(`/products/${productId}/images`, form)
  },
  setPrimary: (productId: number, imageId: number) =>
    apiClient.put<ProductImage[]>(
      `/products/${productId}/images/${imageId}/primary`
    ),
  reorder: (productId: number, imageIds: number[]) =>
    apiClient.put<ProductImage[]>(`/products/${productId}/images/order`, {
      imageIds,
    }),
  remove: (productId: number, imageId: number) =>
    apiClient.delete<void>(`/products/${productId}/images/${imageId}`),
}

/** The product (its gallery) and the lists (their thumbnail) are reloaded after each change. */
export function useImageMutations(productId: number) {
  const queryClient = useQueryClient()
  const refresh = () =>
    queryClient.invalidateQueries({ queryKey: productKeys.all })

  return {
    upload: useMutation({
      mutationFn: (file: File) => imagesApi.upload(productId, file),
    }),
    setPrimary: useMutation({
      mutationFn: (imageId: number) => imagesApi.setPrimary(productId, imageId),
      onSuccess: refresh,
    }),
    reorder: useMutation({
      mutationFn: (imageIds: number[]) =>
        imagesApi.reorder(productId, imageIds),
      onSuccess: refresh,
    }),
    remove: useMutation({
      mutationFn: (imageId: number) => imagesApi.remove(productId, imageId),
      onSuccess: refresh,
    }),
    refresh,
  }
}

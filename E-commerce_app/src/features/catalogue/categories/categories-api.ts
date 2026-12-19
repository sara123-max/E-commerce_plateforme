import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { apiClient } from '@/lib/api-client'

/** A category of the shop (flat list: the tree is built from parentId). Mirrors CategoryDto. */
export interface Category {
  id: number
  name: string
  parentId: number | null
  productCount: number
  childCount: number
}

export interface CategoryInput {
  name: string
  parentId: number | null
}

export const categoriesApi = {
  list: () => apiClient.get<Category[]>('/categories'),
  create: (input: CategoryInput) =>
    apiClient.post<Category>('/categories', input),
  update: (id: number, input: CategoryInput) =>
    apiClient.put<Category>(`/categories/${id}`, input),
  remove: (id: number) => apiClient.delete<void>(`/categories/${id}`),
}

export const categoryKeys = {
  all: ['categories'] as const,
}

export function useCategories() {
  return useQuery({ queryKey: categoryKeys.all, queryFn: categoriesApi.list })
}

/** Create, update and delete: the list is reloaded afterwards (counts change on the server). */
export function useCategoryMutations() {
  const queryClient = useQueryClient()
  const refresh = () =>
    queryClient.invalidateQueries({ queryKey: categoryKeys.all })

  return {
    create: useMutation({
      mutationFn: categoriesApi.create,
      onSuccess: refresh,
    }),
    update: useMutation({
      mutationFn: ({ id, input }: { id: number; input: CategoryInput }) =>
        categoriesApi.update(id, input),
      onSuccess: refresh,
    }),
    remove: useMutation({
      mutationFn: categoriesApi.remove,
      onSuccess: refresh,
    }),
  }
}

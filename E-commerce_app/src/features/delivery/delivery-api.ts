import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { apiClient } from '@/lib/api-client'

export type DeliveryType =
  'HomeDelivery' | 'StorePickup' | 'RelayPoint' | 'Express'

/** A delivery option of the shop (US-073, D23). Mirrors DeliveryMethodDto. */
export interface DeliveryMethod {
  id: number
  name: string
  description: string | null
  type: DeliveryType
  /** Who delivers: the shop itself, INTIGO, Aramex… (information only). */
  carrier: string
  /** TND, 3 decimals. 0 = always free. */
  fee: number
  /** Order subtotal from which delivery is free; null = never. */
  freeShippingThreshold: number | null
  /** Governorates it delivers to (never empty). */
  governorates: string[]
  minDays: number | null
  maxDays: number | null
  /** "2 à 4 jours", built by the server from minDays / maxDays. */
  estimatedDelay: string | null
  isActive: boolean
  sortOrder: number
}

export type DeliveryMethodInput = Omit<DeliveryMethod, 'id' | 'estimatedDelay'>

/** Same limit as the server (DeliveryMethod.MaxPerStore). */
export const MAX_DELIVERY_METHODS = 20

export const deliveryMethodsApi = {
  list: () => apiClient.get<DeliveryMethod[]>('/delivery-methods'),
  create: (input: DeliveryMethodInput) =>
    apiClient.post<DeliveryMethod>('/delivery-methods', input),
  update: (id: number, input: DeliveryMethodInput) =>
    apiClient.put<DeliveryMethod>(`/delivery-methods/${id}`, input),
  remove: (id: number) => apiClient.delete<void>(`/delivery-methods/${id}`),
}

export const deliveryMethodKeys = {
  all: ['delivery-methods'] as const,
}

export function useDeliveryMethods() {
  return useQuery({
    queryKey: deliveryMethodKeys.all,
    queryFn: deliveryMethodsApi.list,
  })
}

/** The body of PUT for an existing method (the API replaces every field). */
export function toDeliveryMethodInput(
  method: DeliveryMethod
): DeliveryMethodInput {
  return {
    name: method.name,
    description: method.description,
    type: method.type,
    carrier: method.carrier,
    fee: method.fee,
    freeShippingThreshold: method.freeShippingThreshold,
    governorates: method.governorates,
    minDays: method.minDays,
    maxDays: method.maxDays,
    isActive: method.isActive,
    sortOrder: method.sortOrder,
  }
}

/** Create, update and delete: the list is reloaded afterwards (the server sorts it). */
export function useDeliveryMethodMutations() {
  const queryClient = useQueryClient()
  const refresh = () =>
    queryClient.invalidateQueries({ queryKey: deliveryMethodKeys.all })

  return {
    create: useMutation({
      mutationFn: deliveryMethodsApi.create,
      onSuccess: refresh,
    }),
    update: useMutation({
      mutationFn: ({ id, input }: { id: number; input: DeliveryMethodInput }) =>
        deliveryMethodsApi.update(id, input),
      onSuccess: refresh,
    }),
    remove: useMutation({
      mutationFn: deliveryMethodsApi.remove,
      onSuccess: refresh,
    }),
  }
}

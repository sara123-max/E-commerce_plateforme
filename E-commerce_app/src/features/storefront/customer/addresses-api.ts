import { useQuery } from '@tanstack/react-query'
import { storefrontClient } from '../api/client'
import { storefrontCatalogueApi, storefrontKeys } from '../api/catalogue-api'

/** The signed-in customer's delivery addresses (API: /api/v1/storefront/account/addresses). */
export interface CustomerAddress {
  id: number
  label: string | null
  fullName: string
  phone: string
  street: string
  city: string
  governorate: string
  postalCode: string | null
  isDefault: boolean
}

export type AddressInput = Omit<CustomerAddress, 'id'>

export const addressesApi = {
  list: () =>
    storefrontClient.get<CustomerAddress[]>('/storefront/account/addresses'),
  create: (input: AddressInput) =>
    storefrontClient.post<CustomerAddress>(
      '/storefront/account/addresses',
      input
    ),
  update: (id: number, input: AddressInput) =>
    storefrontClient.put<CustomerAddress>(
      `/storefront/account/addresses/${id}`,
      input
    ),
  remove: (id: number) =>
    storefrontClient.delete<void>(`/storefront/account/addresses/${id}`),
}

export const addressesKey = () =>
  [...storefrontKeys.all(), 'account', 'addresses'] as const

export function useMyAddresses() {
  return useQuery({ queryKey: addressesKey(), queryFn: addressesApi.list })
}

/** The 24 governorates accepted by the API (for the address form). */
export function useGovernorates() {
  return useQuery({
    queryKey: storefrontKeys.governorates(),
    queryFn: storefrontCatalogueApi.governorates,
    staleTime: Infinity,
  })
}

/** One line for lists: "12 rue de Marseille, 1001 Tunis (Tunis)". */
export function formatAddress(
  a: Pick<CustomerAddress, 'street' | 'city' | 'governorate' | 'postalCode'>
) {
  return `${a.street}, ${a.postalCode ? `${a.postalCode} ` : ''}${a.city} (${a.governorate})`
}

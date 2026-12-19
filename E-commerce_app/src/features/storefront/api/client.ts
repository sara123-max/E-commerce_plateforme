import { createApiClient } from '@/lib/api-client'
import { storefrontApiBaseUrl } from '@/lib/shop-host'
import { getCurrentShop } from '../shop'

/**
 * HTTP client of the storefront: the shop's own API address ("http://fashion.localhost:5000/api/v1"),
 * with the CUSTOMER's session (see customer session), never the merchant's.
 */
export const storefrontApi = createApiClient(() =>
  storefrontApiBaseUrl(getCurrentShop())
)

export const storefrontClient = storefrontApi.client

import { RouterProvider } from 'react-router'
import { AppProviders } from '@/app/providers'
import { createAppRouter } from '@/app/router'
import { shopSubdomainOf } from '@/lib/shop-host'
import { setCurrentShop } from '@/features/storefront/shop'
import { createStorefrontRouter } from '@/features/storefront/router'

/**
 * One app, two faces chosen by the address (Phase 4):
 * - "fashion.localhost:5173" (a shop's subdomain): the shop's storefront, for its customers;
 * - "localhost:5173": the platform, the merchant dashboard and the Super Admin.
 */
const shop = shopSubdomainOf(window.location.hostname)
setCurrentShop(shop)
const router = shop ? createStorefrontRouter() : createAppRouter()

export function App() {
  return (
    <AppProviders area={shop ? 'storefront' : 'platform'}>
      <RouterProvider router={router} />
    </AppProviders>
  )
}

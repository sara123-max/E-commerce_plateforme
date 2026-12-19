/**
 * The shop of this storefront, read ONCE from the page address at start-up (see App.tsx). It only
 * chooses the API address: the API itself finds the shop from the request host, never from the browser.
 */
let currentShop: string | null = null

export function setCurrentShop(shop: string | null) {
  currentShop = shop
}

export function getCurrentShop(): string {
  if (!currentShop) {
    throw new Error(
      'No storefront shop: the app is not running on a shop address.'
    )
  }
  return currentShop
}

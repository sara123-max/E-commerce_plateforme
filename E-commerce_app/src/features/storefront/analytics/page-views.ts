import { useEffect } from 'react'
import { matchPath, useLocation } from 'react-router'
import { storefrontClient } from '../api/client'

const STORAGE_KEY = 'tunishop_visitor_id'

let memoryId: string | null = null
let lastSent: { path: string; at: number } | null = null

function newId() {
  if (typeof crypto !== 'undefined' && 'randomUUID' in crypto) {
    return crypto.randomUUID()
  }
  // Older browsers: a random UUID v4 built by hand.
  return 'xxxxxxxx-xxxx-4xxx-yxxx-xxxxxxxxxxxx'.replace(/[xy]/g, (c) => {
    const r = (Math.random() * 16) | 0
    return (c === 'x' ? r : (r & 0x3) | 0x8).toString(16)
  })
}

/**
 * A random visitor number kept by this browser for this shop (localStorage is per address, so per shop).
 * It identifies nobody: no name, no account, no IP (D51). Without storage, one number per page load.
 */
export function visitorId(): string {
  try {
    const stored = localStorage.getItem(STORAGE_KEY)
    if (stored) return stored
    const created = newId()
    localStorage.setItem(STORAGE_KEY, created)
    return created
  } catch {
    memoryId ??= newId()
    return memoryId
  }
}

/** The product of a product page ("/products/12" → 12), else null. */
export function productIdOf(pathname: string): number | null {
  const match = matchPath('/products/:productId', pathname)
  const id = Number(match?.params.productId)
  return Number.isInteger(id) && id > 0 ? id : null
}

/** Sends one page view (D51). Never blocks or breaks the page: every error is ignored. */
export function sendPageView(pathname: string, now = Date.now()) {
  // The same page twice within a second (React's development double run, a quick re-render): counted once.
  if (lastSent && lastSent.path === pathname && now - lastSent.at < 1000) {
    return
  }
  lastSent = { path: pathname, at: now }
  storefrontClient
    .post('/storefront/visits', {
      visitorId: visitorId(),
      productId: productIdOf(pathname),
    })
    .catch(() => {
      // Audience figures are best effort: a failed count must never bother the visitor.
    })
}

/** Counts a page view each time the visitor opens a page of the shop (only once the shop is available). */
export function usePageViewTracking(enabled: boolean) {
  const { pathname } = useLocation()
  useEffect(() => {
    if (enabled) sendPageView(pathname)
  }, [enabled, pathname])
}

/** Tests only. */
export function resetPageViewsForTests() {
  memoryId = null
  lastSent = null
}

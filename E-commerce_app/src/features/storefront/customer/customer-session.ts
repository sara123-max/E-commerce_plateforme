import { useSyncExternalStore } from 'react'
import { ApiError } from '@/lib/api-client'
import { storefrontApi } from '../api/client'
import { getCurrentShop } from '../shop'
import { customerApi, type CustomerSession } from './customer-api'

/**
 * The customer's session on THIS shop, kept IN MEMORY only (same rules as the merchant session):
 * the access token lives here, never in localStorage; the refresh token is an HttpOnly cookie on
 * the shop's own API address; after a page reload the session is restored with one refresh call.
 */
export type CustomerSessionState =
  | { status: 'loading' }
  | { status: 'authenticated'; session: CustomerSession }
  | { status: 'anonymous'; reason?: 'expired' | 'signed-out' }

let state: CustomerSessionState = { status: 'loading' }
const listeners = new Set<() => void>()

function setState(next: CustomerSessionState) {
  state = next
  listeners.forEach((listener) => listener())
}

export const customerSessionStore = {
  getSnapshot: (): CustomerSessionState => state,
  subscribe(listener: () => void) {
    listeners.add(listener)
    return () => {
      listeners.delete(listener)
    }
  },
}

export function useCustomerSession(): CustomerSessionState {
  return useSyncExternalStore(
    customerSessionStore.subscribe,
    customerSessionStore.getSnapshot,
    customerSessionStore.getSnapshot
  )
}

/** One refresh at a time, in this tab and across tabs: the refresh token is rotated on every use. */
function runExclusive<T>(task: () => Promise<T>): Promise<T> {
  const locks = typeof navigator === 'undefined' ? undefined : navigator.locks
  return locks
    ? locks.request(`tunishop-customer-refresh-${getCurrentShop()}`, task)
    : task()
}

let refreshInFlight: Promise<CustomerSession | null> | null = null

export function refreshCustomerSession(): Promise<CustomerSession | null> {
  refreshInFlight ??= runExclusive(async () => {
    try {
      const session = await customerApi.refresh()
      setState({ status: 'authenticated', session })
      return session
    } catch (error) {
      if (
        error instanceof ApiError &&
        (error.status === 401 || error.status === 403)
      ) {
        setState({
          status: 'anonymous',
          reason: state.status === 'authenticated' ? 'expired' : undefined,
        })
        return null
      }
      if (state.status === 'loading') {
        setState({ status: 'anonymous' })
      }
      throw error
    }
  }).finally(() => {
    refreshInFlight = null
  })

  return refreshInFlight
}

let restoreStarted = false

/** Called once when the storefront starts. */
export function restoreCustomerSession() {
  if (restoreStarted || state.status !== 'loading') return
  restoreStarted = true
  refreshCustomerSession().catch(() => {
    // Server unreachable: the visitor browses as a guest.
  })
}

export function startCustomerSession(session: CustomerSession) {
  setState({ status: 'authenticated', session })
}

/** Name change from the account page. */
export function updateCustomerProfile(customer: CustomerSession['customer']) {
  if (state.status === 'authenticated') {
    setState({
      status: 'authenticated',
      session: { ...state.session, customer },
    })
  }
}

export async function endCustomerSession() {
  try {
    await customerApi.logout()
  } catch {
    // Signed out locally even if the server cannot be reached.
  }
  setState({ status: 'anonymous', reason: 'signed-out' })
}

storefrontApi.configureAuthentication({
  getAccessToken: () =>
    state.status === 'authenticated' ? state.session.accessToken : null,
  refreshAccessToken: async () =>
    (await refreshCustomerSession())?.accessToken ?? null,
})

/** Tests only. */
export function resetCustomerSessionForTests(
  next: CustomerSessionState = { status: 'loading' }
) {
  state = next
  refreshInFlight = null
  restoreStarted = false
  listeners.forEach((listener) => listener())
}

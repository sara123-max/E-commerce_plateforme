import { ApiError, configureAuthentication } from '@/lib/api-client'
import { authApi } from '../api/auth-api'
import type { AuthSession } from '../api/types'

/**
 * The signed-in session, kept IN MEMORY only (brief §8):
 * - the access token (15 min) lives here, never in localStorage;
 * - the refresh token is an HttpOnly cookie the browser sends to /api/v1/auth only;
 * - after a page reload the session is restored with one call to /auth/refresh.
 * The backend stays responsible for authorization: this state only drives the UI.
 */
export type SessionState =
  | { status: 'loading' }
  | { status: 'authenticated'; session: AuthSession }
  | { status: 'anonymous'; reason?: 'expired' | 'signed-out' }

let state: SessionState = { status: 'loading' }
const listeners = new Set<() => void>()

function setState(next: SessionState) {
  state = next
  listeners.forEach((listener) => listener())
}

export const sessionStore = {
  getSnapshot: (): SessionState => state,
  subscribe(listener: () => void) {
    listeners.add(listener)
    return () => {
      listeners.delete(listener)
    }
  },
}

function currentAccessToken() {
  return state.status === 'authenticated' ? state.session.accessToken : null
}

/**
 * One refresh at a time, in this tab AND across tabs (Web Locks API). The refresh token is
 * rotated on every use and a reused token revokes every session, so two parallel refreshes
 * with the same cookie must never happen (React StrictMode, several 401s, several tabs).
 */
function runExclusive<T>(task: () => Promise<T>): Promise<T> {
  const locks = typeof navigator === 'undefined' ? undefined : navigator.locks
  return locks ? locks.request('tunishop-session-refresh', task) : task()
}

let refreshInFlight: Promise<AuthSession | null> | null = null

/** New access token from the refresh cookie. Resolves to null when the session is over. */
export function refreshSession(): Promise<AuthSession | null> {
  refreshInFlight ??= runExclusive(async () => {
    try {
      const session = await authApi.refresh()
      setState({ status: 'authenticated', session })
      return session
    } catch (error) {
      const sessionOver =
        error instanceof ApiError &&
        (error.status === 401 || error.status === 403)

      if (sessionOver) {
        setState({
          status: 'anonymous',
          reason: state.status === 'authenticated' ? 'expired' : undefined,
        })
        return null
      }

      // Server unreachable while starting: show the public pages rather than a spinner forever.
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

/** Called once at start-up: restores the session from the refresh cookie, if any. */
export function restoreSession() {
  if (restoreStarted || state.status !== 'loading') {
    return
  }
  restoreStarted = true
  refreshSession().catch(() => {
    // Network error: already handled (anonymous state).
  })
}

/** After a successful login or sign-up. */
export function startSession(session: AuthSession) {
  setState({ status: 'authenticated', session })
}

/** Logout: closes the session on the server (cookie revoked), then forgets it here. */
export async function endSession() {
  try {
    await authApi.logout()
  } catch {
    // Even if the server cannot be reached, the user is signed out locally.
  }
  setState({ status: 'anonymous', reason: 'signed-out' })
}

configureAuthentication({
  getAccessToken: currentAccessToken,
  refreshAccessToken: async () => (await refreshSession())?.accessToken ?? null,
})

/** Tests only: back to the initial state. */
export function resetSessionForTests(
  next: SessionState = { status: 'loading' }
) {
  state = next
  refreshInFlight = null
  restoreStarted = false
  listeners.forEach((listener) => listener())
}

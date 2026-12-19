import { Navigate, Outlet, useLocation } from 'react-router'
import { Loader2 } from 'lucide-react'
import { useSession } from '../session/use-session'
import { homePathFor, safeReturnPath } from '../session/redirects'

function FullPageLoader() {
  return (
    <div
      role="status"
      className="text-muted-foreground flex min-h-screen items-center justify-center gap-2"
    >
      <Loader2 className="size-5 animate-spin" aria-hidden />
      <span>Chargement…</span>
    </div>
  )
}

/** Navigation state passed to the login page by the guards. */
export interface LoginRedirectState {
  from?: string
  expired?: boolean
}

/**
 * Pages for signed-in users only. The server checks every request anyway: this guard
 * only avoids showing a page the user cannot use.
 */
export function RequireAuth({
  area = 'shop',
}: {
  area?: 'shop' | 'platform-admin'
}) {
  const session = useSession()
  const location = useLocation()

  if (session.status === 'loading') {
    return <FullPageLoader />
  }

  if (session.status === 'anonymous') {
    const state: LoginRedirectState = {
      from: location.pathname + location.search,
      expired: session.reason === 'expired',
    }
    return <Navigate to="/login" replace state={state} />
  }

  const { session: current } = session
  const allowed =
    area === 'platform-admin'
      ? current.user.isSuperAdmin
      : current.store !== null

  return allowed ? <Outlet /> : <Navigate to={homePathFor(current)} replace />
}

/**
 * Login, sign-up, forgot password: a signed-in user is sent away. This is also THE place that
 * redirects right after a login: back to the page that required it, or to the user's home.
 */
export function GuestOnly() {
  const session = useSession()
  const location = useLocation()

  if (session.status === 'loading') {
    return <FullPageLoader />
  }

  if (session.status === 'authenticated') {
    const from = safeReturnPath(
      (location.state as LoginRedirectState | null)?.from
    )
    return <Navigate to={from ?? homePathFor(session.session)} replace />
  }

  return <Outlet />
}

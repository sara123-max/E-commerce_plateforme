import { Navigate, Outlet, useLocation } from 'react-router'
import { Loader2 } from 'lucide-react'
import { safeReturnPath } from '@/features/auth/session/redirects'
import { useCustomerSession } from './customer-session'

/** Navigation state passed to the customer login page. */
export interface CustomerLoginState {
  from?: string
  expired?: boolean
}

function Waiting() {
  return (
    <div
      role="status"
      className="flex items-center justify-center gap-2 py-24 text-black/60"
    >
      <Loader2 className="size-5 animate-spin" aria-hidden />
      Chargement…
    </div>
  )
}

/** Pages of a signed-in customer (account, checkout). The API checks every request anyway. */
export function RequireCustomer() {
  const session = useCustomerSession()
  const location = useLocation()

  if (session.status === 'loading') return <Waiting />

  if (session.status === 'anonymous') {
    const state: CustomerLoginState = {
      from: location.pathname + location.search,
      expired: session.reason === 'expired',
    }
    return <Navigate to="/login" replace state={state} />
  }

  return <Outlet />
}

/** Login, sign-up, forgot password: a signed-in customer goes back where they came from. */
export function CustomerGuestOnly() {
  const session = useCustomerSession()
  const location = useLocation()

  if (session.status === 'loading') return <Waiting />

  if (session.status === 'authenticated') {
    const from = safeReturnPath(
      (location.state as CustomerLoginState | null)?.from
    )
    return <Navigate to={from ?? '/account'} replace />
  }

  return <Outlet />
}

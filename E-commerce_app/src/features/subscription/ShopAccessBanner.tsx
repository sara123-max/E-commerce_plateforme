import { Link } from 'react-router'
import { Ban, Clock, Lock } from 'lucide-react'
import { ApiError } from '@/lib/api-client'
import { useCan } from '@/features/auth/session/use-can'
import { Permissions } from '@/lib/permissions'
import { daysLeft, periodEnd } from './subscription-labels'
import { useCurrentSubscription } from './subscription-api'

/** Shown when the trial ends in this many days or less. */
const TRIAL_WARNING_DAYS = 3

/**
 * Banner at the top of the dashboard (D39, D40): shop suspended by the platform, trial / subscription over
 * (read-only), or trial ending soon. Comfort only: the API refuses the forbidden actions itself.
 */
export function ShopAccessBanner() {
  const canRead = useCan(Permissions.SubscriptionRead)
  const state = useCurrentSubscription(canRead)

  if (
    state.error instanceof ApiError &&
    state.error.status === 403 &&
    state.error.problem?.code === 'store_suspended'
  ) {
    return (
      <div
        role="alert"
        className="flex items-start justify-center gap-2 bg-[#FCD7D4] px-4 py-2.5 text-sm text-[#8A1C12]"
      >
        <Ban className="mt-0.5 size-4 shrink-0" aria-hidden />
        <span>
          <strong>Boutique suspendue.</strong> {state.error.message}
        </span>
      </div>
    )
  }

  const data = state.data
  if (!data) return null

  if (data.access === 'ReadOnly') {
    return (
      <div
        role="alert"
        className="flex flex-wrap items-center justify-center gap-x-3 gap-y-1 bg-amber-100 px-4 py-2.5 text-sm text-amber-900"
      >
        <span className="flex items-center gap-2">
          <Lock className="size-4 shrink-0" aria-hidden />
          Votre essai gratuit ou votre abonnement est terminé : la boutique est
          fermée au public et le tableau de bord est en lecture seule.
        </span>
        <Link to="/dashboard/subscription" className="font-semibold underline">
          Choisir une formule
        </Link>
      </div>
    )
  }

  const current = data.current
  const end = current ? periodEnd(current) : null
  if (current?.isTrial && end && !data.pending) {
    const left = daysLeft(end)
    if (left <= TRIAL_WARNING_DAYS) {
      return (
        <div
          role="status"
          className="flex flex-wrap items-center justify-center gap-x-3 gap-y-1 bg-sky-100 px-4 py-2.5 text-sm text-sky-900"
        >
          <span className="flex items-center gap-2">
            <Clock className="size-4 shrink-0" aria-hidden />
            {left === 0
              ? "Votre essai gratuit se termine aujourd'hui."
              : `Votre essai gratuit se termine dans ${left} jour${left > 1 ? 's' : ''}.`}
          </span>
          <Link
            to="/dashboard/subscription"
            className="font-semibold underline"
          >
            Choisir une formule
          </Link>
        </div>
      )
    }
  }

  return null
}

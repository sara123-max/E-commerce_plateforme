import { Link, useSearchParams } from 'react-router'
import { Search } from 'lucide-react'
import { FormAlert } from '@/components/shared/FormAlert'
import { PageHeader } from '@/components/shared/PageHeader'
import { Pagination } from '@/components/shared/Pagination'
import { StatusPill } from '@/components/shared/StatusPill'
import { formatDate } from '@/features/orders/order-labels'
import {
  billingPeriodLabels,
  subscriptionStatus,
} from '@/features/subscription/subscription-labels'
import type { BillingPeriod } from '@/features/subscription/subscription-api'
import { useDebouncedValue } from '@/hooks/use-debounced-value'
import { formatPrice } from '@/lib/money'
import { cn } from '@/lib/utils'
import {
  useAdminSubscriptions,
  type AdminSubscriptionParams,
} from '../admin-api'
import { AdminCard, AdminEmpty, AdminLoading } from '../admin-ui'
import { filterControlClass, thClass } from '../admin-labels'

const PAGE_SIZE = 20

/** Every subscription of the platform (US-061): trials, requests, paid periods, cancellations. */
export function AdminSubscriptionsPage() {
  const [params, setParams] = useSearchParams()
  const searchText = params.get('q') ?? ''
  const status = (params.get('status') ?? '') as
    NonNullable<AdminSubscriptionParams['status']> | ''
  const period = (params.get('period') ?? '') as BillingPeriod | ''
  const cancelling = params.get('cancelling') === '1'
  const pageParam = Number(params.get('page'))
  const page = Number.isInteger(pageParam) && pageParam > 1 ? pageParam : 1
  const search = useDebouncedValue(searchText.trim())

  const list = useAdminSubscriptions({
    page,
    pageSize: PAGE_SIZE,
    search: search || undefined,
    status: status || undefined,
    billingPeriod: period || undefined,
    cancellationRequested: cancelling || undefined,
  })
  const data = list.data

  function setParam(key: string, value: string) {
    setParams(
      (current) => {
        const next = new URLSearchParams(current)
        if (value) next.set(key, value)
        else next.delete(key)
        if (key !== 'page') next.delete('page')
        return next
      },
      { replace: key === 'q' }
    )
  }

  return (
    <section>
      <PageHeader
        title="Abonnements"
        description="Essais, demandes, périodes payées et résiliations de toutes les boutiques."
      />
      <AdminCard>
        <div role="search" className="mb-4 flex flex-wrap items-center gap-2">
          <div className="relative min-w-52 flex-1 sm:max-w-sm">
            <Search
              className="text-muted-foreground pointer-events-none absolute top-1/2 left-3 size-4 -translate-y-1/2"
              aria-hidden
            />
            <input
              type="search"
              aria-label="Rechercher une boutique"
              placeholder="Boutique"
              value={searchText}
              onChange={(event) => setParam('q', event.target.value)}
              className={cn(filterControlClass, 'w-full pl-9')}
            />
          </div>
          <select
            aria-label="Statut"
            value={status}
            onChange={(event) => setParam('status', event.target.value)}
            className={filterControlClass}
          >
            <option value="">Tous les statuts</option>
            <option value="Trial">Essais</option>
            <option value="Pending">En attente de paiement</option>
            <option value="Active">Actifs</option>
            <option value="Expired">Expirés</option>
            <option value="Cancelled">Résiliés</option>
          </select>
          <select
            aria-label="Facturation"
            value={period}
            onChange={(event) => setParam('period', event.target.value)}
            className={filterControlClass}
          >
            <option value="">Mensuel et annuel</option>
            <option value="Monthly">Mensuel</option>
            <option value="Yearly">Annuel</option>
          </select>
          <label className="flex items-center gap-2 text-sm">
            <input
              type="checkbox"
              checked={cancelling}
              onChange={(event) =>
                setParam('cancelling', event.target.checked ? '1' : '')
              }
              className="size-4"
            />
            Résiliation demandée
          </label>
        </div>

        {list.isPending ? (
          <AdminLoading>Chargement des abonnements…</AdminLoading>
        ) : list.isError ? (
          <FormAlert>{list.error.message}</FormAlert>
        ) : data && data.items.length === 0 ? (
          <AdminEmpty>
            Aucun abonnement ne correspond à ces critères.
          </AdminEmpty>
        ) : data ? (
          <>
            <div
              className={cn(
                'overflow-x-auto',
                list.isPlaceholderData && 'opacity-60'
              )}
            >
              <table className="w-full text-sm">
                <caption className="sr-only">Abonnements</caption>
                <thead className="bg-muted/60 text-left">
                  <tr>
                    <th scope="col" className={cn(thClass, 'rounded-l-lg')}>
                      Boutique
                    </th>
                    <th scope="col" className={thClass}>
                      Formule
                    </th>
                    <th scope="col" className={thClass}>
                      Statut
                    </th>
                    <th scope="col" className={thClass}>
                      Période
                    </th>
                    <th
                      scope="col"
                      className={cn(thClass, 'rounded-r-lg text-right')}
                    >
                      Payé
                    </th>
                  </tr>
                </thead>
                <tbody>
                  {data.items.map((row) => {
                    const state = subscriptionStatus({
                      ...row,
                      maxProducts: null,
                      maxUsers: null,
                    })
                    const end = row.isTrial ? row.trialEndsAt : row.endsAt
                    return (
                      <tr key={row.id} className="border-b last:border-0">
                        <td className="px-4 py-3">
                          <Link
                            to={`/admin/stores/${row.storeId}`}
                            className="font-semibold hover:underline"
                          >
                            {row.storeName}
                          </Link>
                        </td>
                        <td className="px-4 py-3">
                          {row.isTrial ? 'Essai gratuit' : row.planName}
                          {row.billingPeriod
                            ? ` · ${billingPeriodLabels[row.billingPeriod]}`
                            : ''}
                        </td>
                        <td className="px-4 py-3">
                          <StatusPill tone={state.tone}>
                            {state.label}
                          </StatusPill>
                        </td>
                        <td className="text-muted-foreground px-4 py-3">
                          {row.startsAt && end
                            ? `${formatDate(row.startsAt)} – ${formatDate(end)}`
                            : row.requestedAt
                              ? `Demandée le ${formatDate(row.requestedAt)}`
                              : '—'}
                        </td>
                        <td className="px-4 py-3 text-right tabular-nums">
                          {row.amountPaid !== null
                            ? formatPrice(row.amountPaid)
                            : '—'}
                        </td>
                      </tr>
                    )
                  })}
                </tbody>
              </table>
            </div>
            <Pagination
              page={data.page}
              pageSize={data.pageSize}
              total={data.total}
              totalPages={data.totalPages}
              itemLabel="abonnements"
              onPageChange={(next) => setParam('page', String(next))}
            />
          </>
        ) : null}
      </AdminCard>
    </section>
  )
}

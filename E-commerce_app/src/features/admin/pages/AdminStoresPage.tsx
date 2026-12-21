import { Link, useSearchParams } from 'react-router'
import { Search } from 'lucide-react'
import { FormAlert } from '@/components/shared/FormAlert'
import { PageHeader } from '@/components/shared/PageHeader'
import { Pagination } from '@/components/shared/Pagination'
import { StatusPill } from '@/components/shared/StatusPill'
import { formatDate } from '@/features/orders/order-labels'
import { useDebouncedValue } from '@/hooks/use-debounced-value'
import { cn } from '@/lib/utils'
import {
  useAdminStores,
  type AdminSubscriptionState,
  type StoreStatus,
} from '../admin-api'
import { AdminCard, AdminEmpty, AdminLoading } from '../admin-ui'
import {
  filterControlClass,
  storeStatusLabels,
  storeStatusTones,
  subscriptionStateLabels,
  subscriptionStateTones,
  thClass,
} from '../admin-labels'

const PAGE_SIZE = 20

/** Every shop of the platform (US-059): search, filters, status, subscription and pending payment. */
export function AdminStoresPage() {
  const [params, setParams] = useSearchParams()
  const searchText = params.get('q') ?? ''
  const status = (params.get('status') ?? '') as StoreStatus | ''
  const state = (params.get('state') ?? '') as AdminSubscriptionState | ''
  const pendingOnly = params.get('pending') === '1'
  const pageParam = Number(params.get('page'))
  const page = Number.isInteger(pageParam) && pageParam > 1 ? pageParam : 1
  const search = useDebouncedValue(searchText.trim())

  const stores = useAdminStores({
    page,
    pageSize: PAGE_SIZE,
    search: search || undefined,
    status: status || undefined,
    subscriptionState: state || undefined,
    hasPendingRequest: pendingOnly || undefined,
  })
  const data = stores.data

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
        title="Boutiques"
        description="Toutes les boutiques de la plateforme, leur statut et leur abonnement."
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
              placeholder="Nom ou sous-domaine"
              value={searchText}
              onChange={(event) => setParam('q', event.target.value)}
              className={cn(filterControlClass, 'w-full pl-9')}
            />
          </div>
          <select
            aria-label="Statut de la boutique"
            value={status}
            onChange={(event) => setParam('status', event.target.value)}
            className={filterControlClass}
          >
            <option value="">Tous les statuts</option>
            <option value="Active">Actives</option>
            <option value="Suspended">Suspendues</option>
          </select>
          <select
            aria-label="Abonnement"
            value={state}
            onChange={(event) => setParam('state', event.target.value)}
            className={filterControlClass}
          >
            <option value="">Tous les abonnements</option>
            <option value="Trial">En essai</option>
            <option value="Active">Abonnées</option>
            <option value="Expired">Expirées</option>
          </select>
          <label className="flex items-center gap-2 text-sm">
            <input
              type="checkbox"
              checked={pendingOnly}
              onChange={(event) =>
                setParam('pending', event.target.checked ? '1' : '')
              }
              className="size-4"
            />
            Paiement en attente
          </label>
        </div>

        {stores.isPending ? (
          <AdminLoading>Chargement des boutiques…</AdminLoading>
        ) : stores.isError ? (
          <FormAlert>{stores.error.message}</FormAlert>
        ) : data && data.items.length === 0 ? (
          <AdminEmpty>Aucune boutique ne correspond à ces critères.</AdminEmpty>
        ) : data ? (
          <>
            <div
              className={cn(
                'overflow-x-auto',
                stores.isPlaceholderData && 'opacity-60'
              )}
            >
              <table className="w-full text-sm">
                <caption className="sr-only">
                  Boutiques de la plateforme
                </caption>
                <thead className="bg-muted/60 text-left">
                  <tr>
                    <th scope="col" className={cn(thClass, 'rounded-l-lg')}>
                      Boutique
                    </th>
                    <th scope="col" className={thClass}>
                      Statut
                    </th>
                    <th scope="col" className={thClass}>
                      Abonnement
                    </th>
                    <th scope="col" className={thClass}>
                      Fin de période
                    </th>
                    <th scope="col" className={cn(thClass, 'rounded-r-lg')}>
                      Créée le
                    </th>
                  </tr>
                </thead>
                <tbody>
                  {data.items.map((store) => (
                    <tr key={store.id} className="border-b last:border-0">
                      <td className="px-4 py-3">
                        <Link
                          to={`/admin/stores/${store.id}`}
                          className="font-semibold hover:underline"
                        >
                          {store.name}
                        </Link>
                        <p className="text-muted-foreground text-xs">
                          {store.subdomain}.tunishop.com
                        </p>
                      </td>
                      <td className="px-4 py-3">
                        <StatusPill tone={storeStatusTones[store.status]}>
                          {storeStatusLabels[store.status]}
                        </StatusPill>
                      </td>
                      <td className="px-4 py-3">
                        <div className="flex flex-wrap items-center gap-2">
                          <StatusPill
                            tone={
                              subscriptionStateTones[store.subscriptionState]
                            }
                          >
                            {subscriptionStateLabels[store.subscriptionState]}
                          </StatusPill>
                          {store.planName ? (
                            <span>{store.planName}</span>
                          ) : null}
                          {store.hasPendingRequest ? (
                            <StatusPill tone="warning">
                              Paiement en attente
                            </StatusPill>
                          ) : null}
                        </div>
                      </td>
                      <td className="text-muted-foreground px-4 py-3">
                        {store.subscriptionEndsAt
                          ? formatDate(store.subscriptionEndsAt)
                          : '—'}
                      </td>
                      <td className="text-muted-foreground px-4 py-3">
                        {formatDate(store.created)}
                      </td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
            <Pagination
              page={data.page}
              pageSize={data.pageSize}
              total={data.total}
              totalPages={data.totalPages}
              itemLabel="boutiques"
              onPageChange={(next) => setParam('page', String(next))}
            />
          </>
        ) : null}
      </AdminCard>
    </section>
  )
}

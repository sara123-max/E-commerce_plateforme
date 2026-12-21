import { Link, useSearchParams } from 'react-router'
import { Info, RefreshCw, Search } from 'lucide-react'
import { Button } from '@/components/ui/button'
import { FormAlert } from '@/components/shared/FormAlert'
import { PageHeader } from '@/components/shared/PageHeader'
import { Pagination } from '@/components/shared/Pagination'
import { StatusPill } from '@/components/shared/StatusPill'
import { formatDateTime } from '@/features/orders/order-labels'
import { useDebouncedValue } from '@/hooks/use-debounced-value'
import { cn } from '@/lib/utils'
import { useMonitoring } from '../admin-api'
import { AdminCard, AdminLoading } from '../admin-ui'
import {
  filterControlClass,
  formatBytes,
  storeStatusLabels,
  storeStatusTones,
  thClass,
} from '../admin-labels'

const PAGE_SIZE = 20

/**
 * Platform monitoring (US-062, D47): real measures only — the API process, the database, the requests since the API
 * started and each shop's usage. What cannot be measured here is listed, never estimated.
 */
export function AdminMonitoringPage() {
  const [params, setParams] = useSearchParams()
  const searchText = params.get('q') ?? ''
  const pageParam = Number(params.get('page'))
  const page = Number.isInteger(pageParam) && pageParam > 1 ? pageParam : 1
  const search = useDebouncedValue(searchText.trim())
  const monitoring = useMonitoring({
    page,
    pageSize: PAGE_SIZE,
    search: search || undefined,
  })
  const data = monitoring.data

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
    <section className="space-y-6">
      <PageHeader
        title="Supervision"
        description="Mesures réelles de la plateforme. Ce qui ne peut pas être mesuré est indiqué, jamais estimé."
        actions={
          <Button
            variant="outline"
            size="lg"
            onClick={() => monitoring.refetch()}
            disabled={monitoring.isFetching}
          >
            <RefreshCw
              className={cn(monitoring.isFetching && 'animate-spin')}
              aria-hidden
            />
            Actualiser
          </Button>
        }
      />

      {monitoring.isPending ? (
        <AdminLoading>Mesure en cours…</AdminLoading>
      ) : monitoring.isError ? (
        <FormAlert>{monitoring.error.message}</FormAlert>
      ) : data ? (
        <>
          <dl className="grid gap-4 sm:grid-cols-2 xl:grid-cols-4">
            <Metric
              label="Processeur (API)"
              value={
                data.process.cpuUsagePercent === null
                  ? 'Non mesuré'
                  : `${data.process.cpuUsagePercent.toLocaleString('fr-FR')} %`
              }
              hint={`Sur ${data.process.cpuSampleMilliseconds} ms, ${data.process.processorCount} cœurs`}
            />
            <Metric
              label="Mémoire (API)"
              value={formatBytes(data.process.workingSetBytes)}
              hint={`Dont ${formatBytes(data.process.managedMemoryBytes)} gérée par .NET`}
            />
            <Metric
              label="Base de données"
              value={formatBytes(data.databaseSizeBytes)}
              hint="Taille totale PostgreSQL"
            />
            <Metric
              label="Requêtes"
              value={data.requests.total.toLocaleString('fr-FR')}
              hint={`Depuis le ${formatDateTime(data.requests.since)} (redémarrage)`}
            />
          </dl>
          <p className="text-muted-foreground -mt-2 text-xs">
            Mesuré le {formatDateTime(data.measuredAt)} · API démarrée le{' '}
            {formatDateTime(data.process.startedAt)}
          </p>

          <AdminCard>
            <div className="mb-4 flex flex-wrap items-center justify-between gap-3">
              <h2 className="font-semibold">Utilisation par boutique</h2>
              <div role="search" className="relative min-w-52 sm:max-w-sm">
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
            </div>
            <div
              className={cn(
                'overflow-x-auto',
                monitoring.isPlaceholderData && 'opacity-60'
              )}
            >
              <table className="w-full text-sm">
                <caption className="sr-only">Utilisation par boutique</caption>
                <thead className="bg-muted/60 text-left">
                  <tr>
                    <th scope="col" className={cn(thClass, 'rounded-l-lg')}>
                      Boutique
                    </th>
                    <th scope="col" className={cn(thClass, 'text-right')}>
                      Requêtes
                    </th>
                    <th scope="col" className={cn(thClass, 'text-right')}>
                      Produits
                    </th>
                    <th scope="col" className={cn(thClass, 'text-right')}>
                      Commandes
                    </th>
                    <th scope="col" className={cn(thClass, 'text-right')}>
                      Clients
                    </th>
                    <th scope="col" className={cn(thClass, 'text-right')}>
                      Membres
                    </th>
                    <th
                      scope="col"
                      className={cn(thClass, 'rounded-r-lg text-right')}
                    >
                      Images
                    </th>
                  </tr>
                </thead>
                <tbody>
                  {data.shops.items.map((shop) => (
                    <tr key={shop.storeId} className="border-b last:border-0">
                      <td className="px-4 py-3">
                        <div className="flex items-center gap-2">
                          <Link
                            to={`/admin/stores/${shop.storeId}`}
                            className="font-semibold hover:underline"
                          >
                            {shop.name}
                          </Link>
                          {shop.status !== 'Active' ? (
                            <StatusPill tone={storeStatusTones[shop.status]}>
                              {storeStatusLabels[shop.status]}
                            </StatusPill>
                          ) : null}
                        </div>
                        <p className="text-muted-foreground text-xs">
                          {shop.subdomain}
                        </p>
                      </td>
                      <td className="px-4 py-3 text-right tabular-nums">
                        {shop.requests.toLocaleString('fr-FR')}
                      </td>
                      <td className="px-4 py-3 text-right tabular-nums">
                        {shop.products.toLocaleString('fr-FR')}
                      </td>
                      <td className="px-4 py-3 text-right tabular-nums">
                        {shop.orders.toLocaleString('fr-FR')}
                      </td>
                      <td className="px-4 py-3 text-right tabular-nums">
                        {shop.customers.toLocaleString('fr-FR')}
                      </td>
                      <td className="px-4 py-3 text-right tabular-nums">
                        {shop.members}
                      </td>
                      <td className="px-4 py-3 text-right whitespace-nowrap tabular-nums">
                        {formatBytes(shop.storageBytes)}
                      </td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
            <Pagination
              page={data.shops.page}
              pageSize={data.shops.pageSize}
              total={data.shops.total}
              totalPages={data.shops.totalPages}
              itemLabel="boutiques"
              onPageChange={(next) => setParam('page', String(next))}
            />
          </AdminCard>

          <AdminCard>
            <h2 className="mb-3 flex items-center gap-2 font-semibold">
              <Info className="size-4 text-[#31487A]" aria-hidden />
              Non mesuré sur cette installation
            </h2>
            <ul className="text-muted-foreground list-disc space-y-1 pl-5 text-sm">
              {data.notMeasured.map((line) => (
                <li key={line}>{line}</li>
              ))}
            </ul>
          </AdminCard>
        </>
      ) : null}
    </section>
  )
}

function Metric({
  label,
  value,
  hint,
}: {
  label: string
  value: string
  hint: string
}) {
  return (
    <div className="rounded-2xl bg-white p-4 shadow-sm">
      <dt className="text-sm font-medium text-slate-500">{label}</dt>
      <dd>
        <p className="mt-2 text-xl font-bold tabular-nums">{value}</p>
        <p className="mt-1 text-xs text-slate-400">{hint}</p>
      </dd>
    </div>
  )
}

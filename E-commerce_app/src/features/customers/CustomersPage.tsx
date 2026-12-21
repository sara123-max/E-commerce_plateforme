import { Link, useSearchParams } from 'react-router'
import { Loader2, RotateCcw, Search, UserX, Users } from 'lucide-react'
import type { ReactNode } from 'react'
import { Button } from '@/components/ui/button'
import { FormAlert } from '@/components/shared/FormAlert'
import { PageHeader } from '@/components/shared/PageHeader'
import { Pagination } from '@/components/shared/Pagination'
import { StatusPill } from '@/components/shared/StatusPill'
import { useDebouncedValue } from '@/hooks/use-debounced-value'
import { formatPrice } from '@/lib/money'
import { cn } from '@/lib/utils'
import { formatDate } from '../orders/order-labels'
import {
  useCustomers,
  type CustomerListParams,
  type CustomerSort,
  type CustomerStatusFilter,
} from './customers-api'

const PAGE_SIZE = 20

const sortLabels: Record<CustomerSort, string> = {
  Recent: 'Plus récents',
  Name: 'Nom (A → Z)',
  TotalSpent: 'Total dépensé',
  LastOrder: 'Dernière commande',
}

function readFilters(params: URLSearchParams) {
  const oneOf = <T extends string>(
    value: string | null,
    allowed: readonly T[]
  ) => (allowed.includes(value as T) ? (value as T) : undefined)
  const page = Number(params.get('page'))
  return {
    search: params.get('q') ?? '',
    status: oneOf<CustomerStatusFilter>(params.get('status'), [
      'Active',
      'Blocked',
    ]),
    sort: oneOf<CustomerSort>(params.get('sort'), [
      'Name',
      'TotalSpent',
      'LastOrder',
    ]),
    page: Number.isInteger(page) && page > 1 ? page : 1,
  }
}

/** The shop's customers (Figma "All Customers", US-024): totals, search, status, sort, pages. */
export function CustomersPage() {
  const [params, setParams] = useSearchParams()
  const filters = readFilters(params)
  const search = useDebouncedValue(filters.search.trim())

  const query: CustomerListParams = {
    page: filters.page,
    pageSize: PAGE_SIZE,
    search: search || undefined,
    status: filters.status,
    sort: filters.sort,
  }
  const customers = useCustomers(query)
  const all = useCustomers({ pageSize: 1 })
  const blocked = useCustomers({ pageSize: 1, status: 'Blocked' })
  const data = customers.data

  function setFilter(key: string, value: string | undefined) {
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

  const hasFilters = filters.search !== '' || filters.status !== undefined
  const selectClass =
    'border-input focus-visible:border-ring focus-visible:ring-ring/50 h-9 rounded-lg border bg-white px-2.5 text-sm outline-none focus-visible:ring-3'

  return (
    <section>
      <PageHeader
        title="Clients"
        description="Les clients inscrits sur votre boutique."
      />

      <div className="mb-6 grid gap-4 sm:grid-cols-2">
        <KpiCard
          label="Total clients"
          value={all.data?.total}
          icon={<Users className="size-6" aria-hidden />}
          className="bg-[var(--tone-lavender-bg)] text-[var(--tone-lavender-ink)]"
        />
        <KpiCard
          label="Clients bloqués"
          value={blocked.data?.total}
          icon={<UserX className="size-6" aria-hidden />}
          className="bg-[#FCD7D4] text-[#C4261A]"
        />
      </div>

      <div className="rounded-2xl bg-white p-4 shadow-sm md:p-6">
        <div role="search" className="mb-4 flex flex-wrap items-center gap-2">
          <div className="relative min-w-52 flex-1">
            <Search
              className="text-muted-foreground pointer-events-none absolute top-1/2 left-3 size-4 -translate-y-1/2"
              aria-hidden
            />
            <input
              type="search"
              aria-label="Rechercher un client"
              placeholder="Nom, e-mail ou téléphone"
              value={filters.search}
              onChange={(event) => setFilter('q', event.target.value)}
              className="bg-muted/60 focus-visible:ring-ring/50 h-9 w-full rounded-full border-0 pr-3 pl-9 text-sm outline-none focus-visible:ring-3"
            />
          </div>
          <select
            aria-label="Statut"
            className={selectClass}
            value={filters.status ?? ''}
            onChange={(event) => setFilter('status', event.target.value)}
          >
            <option value="">Tous les statuts</option>
            <option value="Active">Actifs</option>
            <option value="Blocked">Bloqués</option>
          </select>
          <select
            aria-label="Trier par"
            className={selectClass}
            value={filters.sort ?? 'Recent'}
            onChange={(event) =>
              setFilter(
                'sort',
                event.target.value === 'Recent' ? undefined : event.target.value
              )
            }
          >
            {Object.entries(sortLabels).map(([value, label]) => (
              <option key={value} value={value}>
                {label}
              </option>
            ))}
          </select>
          {hasFilters ? (
            <Button
              variant="ghost"
              className="text-destructive hover:text-destructive h-9"
              onClick={() =>
                setParams(filters.sort ? { sort: filters.sort } : {})
              }
            >
              <RotateCcw aria-hidden />
              Réinitialiser
            </Button>
          ) : null}
        </div>

        {customers.isPending ? (
          <p
            role="status"
            className="text-muted-foreground flex items-center justify-center gap-2 py-16 text-sm"
          >
            <Loader2 className="size-4 animate-spin" aria-hidden />
            Chargement des clients…
          </p>
        ) : customers.isError ? (
          <FormAlert>{customers.error.message}</FormAlert>
        ) : data && data.items.length === 0 ? (
          <div className="flex flex-col items-center gap-3 py-16 text-center">
            <span className="bg-muted text-muted-foreground flex size-14 items-center justify-center rounded-2xl">
              <Users className="size-7" aria-hidden />
            </span>
            <p className="font-semibold">
              {hasFilters
                ? 'Aucun client ne correspond à ces critères.'
                : 'Aucun client inscrit pour le moment.'}
            </p>
          </div>
        ) : data ? (
          <>
            <div
              className={cn(
                'overflow-x-auto',
                customers.isPlaceholderData && 'opacity-60'
              )}
            >
              <table className="w-full text-sm">
                <thead>
                  <tr className="text-muted-foreground border-b text-left">
                    <th scope="col" className="pr-3 pb-3 font-medium">
                      Client
                    </th>
                    <th
                      scope="col"
                      className="hidden pr-3 pb-3 font-medium md:table-cell"
                    >
                      Téléphone
                    </th>
                    <th
                      scope="col"
                      className="hidden pr-3 pb-3 font-medium lg:table-cell"
                    >
                      E-mail
                    </th>
                    <th
                      scope="col"
                      className="pr-3 pb-3 text-center font-medium"
                    >
                      Commandes
                    </th>
                    <th
                      scope="col"
                      className="hidden pr-3 pb-3 text-right font-medium sm:table-cell"
                    >
                      Total dépensé
                    </th>
                    <th
                      scope="col"
                      className="pr-3 pb-3 text-center font-medium"
                    >
                      Statut
                    </th>
                  </tr>
                </thead>
                <tbody>
                  {data.items.map((customer) => (
                    <tr key={customer.id} className="border-b last:border-b-0">
                      <td className="py-3 pr-3">
                        <Link
                          to={`/dashboard/customers/${customer.id}`}
                          className="hover:text-primary font-semibold"
                        >
                          {customer.fullName}
                        </Link>
                        <span className="text-muted-foreground block text-xs">
                          Inscrit le {formatDate(customer.registeredAt)}
                        </span>
                      </td>
                      <td className="text-muted-foreground hidden py-3 pr-3 whitespace-nowrap md:table-cell">
                        {customer.phone ?? '—'}
                      </td>
                      <td className="text-muted-foreground hidden py-3 pr-3 break-all lg:table-cell">
                        {customer.email ?? '—'}
                      </td>
                      <td className="py-3 text-center tabular-nums">
                        {customer.orderCount}
                      </td>
                      <td className="hidden py-3 pr-3 text-right font-semibold whitespace-nowrap tabular-nums sm:table-cell">
                        {formatPrice(customer.totalSpent)}
                      </td>
                      <td className="py-3 text-center">
                        <StatusPill
                          tone={customer.isBlocked ? 'danger' : 'success'}
                        >
                          {customer.isBlocked ? 'Bloqué' : 'Actif'}
                        </StatusPill>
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
              itemLabel="clients"
              onPageChange={(next) =>
                setFilter('page', next > 1 ? String(next) : undefined)
              }
            />
          </>
        ) : null}
      </div>
    </section>
  )
}

function KpiCard({
  label,
  value,
  icon,
  className,
}: {
  label: string
  value: number | undefined
  icon: ReactNode
  className: string
}) {
  return (
    <div className="flex items-center justify-between rounded-2xl bg-white p-5 shadow-sm">
      <div>
        <p className="text-muted-foreground text-sm font-medium">{label}</p>
        <p className="mt-2 text-3xl font-bold tabular-nums">{value ?? '—'}</p>
      </div>
      <span
        className={cn(
          'flex size-14 items-center justify-center rounded-2xl',
          className
        )}
      >
        {icon}
      </span>
    </div>
  )
}

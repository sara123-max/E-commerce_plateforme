import { Link, useSearchParams } from 'react-router'
import { Inbox, Loader2, RotateCcw, Search } from 'lucide-react'
import { Button } from '@/components/ui/button'
import { FormAlert } from '@/components/shared/FormAlert'
import { PageHeader } from '@/components/shared/PageHeader'
import { Pagination } from '@/components/shared/Pagination'
import { StatusPill } from '@/components/shared/StatusPill'
import { useDebouncedValue } from '@/hooks/use-debounced-value'
import { formatPrice } from '@/lib/money'
import { cn } from '@/lib/utils'
import {
  formatDate,
  orderStatusLabels,
  orderStatusTabs,
  paymentStatusLabels,
  paymentStatusTones,
} from './order-labels'
import {
  useOrderStatusCounts,
  useOrders,
  type OrderListParams,
  type OrderStatus,
} from './orders-api'
import { OrderStatusPill } from './OrderStatusPill'
import { OrderRowActions } from './OrderRowActions'
import { useCan } from '@/features/auth/session/use-can'
import { Permissions } from '@/lib/permissions'

const PAGE_SIZE = 20
const DAY = /^\d{4}-\d{2}-\d{2}$/

/** Filters live in the address (?status=…&q=…) so "back" from an order returns to the same list. */
function readFilters(params: URLSearchParams) {
  const status = params.get('status') as OrderStatus | null
  const page = Number(params.get('page'))
  const day = (value: string | null) =>
    value && DAY.test(value) ? value : undefined
  return {
    search: params.get('q') ?? '',
    status: status && orderStatusTabs.includes(status) ? status : undefined,
    from: day(params.get('from')),
    to: day(params.get('to')),
    page: Number.isInteger(page) && page > 1 ? page : 1,
  }
}

/** The shop's orders (US-020): tabs per status, search, dates, newest first. */
export function OrdersPage() {
  const [params, setParams] = useSearchParams()
  const filters = readFilters(params)
  const canUpdate = useCan(Permissions.OrdersStatusUpdate)
  const search = useDebouncedValue(filters.search.trim())
  const counts = useOrderStatusCounts()

  const query: OrderListParams = {
    page: filters.page,
    pageSize: PAGE_SIZE,
    search: search || undefined,
    status: filters.status,
    from: filters.from,
    to: filters.to,
  }
  const orders = useOrders(query)
  const data = orders.data

  /** Changes one filter; any filter change goes back to page 1. */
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

  const countOf = (status: OrderStatus) =>
    counts.data?.find((c) => c.status === status)?.count
  const totalCount = counts.data?.reduce((sum, c) => sum + c.count, 0)
  const hasFilters =
    filters.search !== '' ||
    filters.from !== undefined ||
    filters.to !== undefined

  const inputClass =
    'border-input focus-visible:border-ring focus-visible:ring-ring/50 h-9 rounded-lg border bg-white px-2.5 text-sm outline-none focus-visible:ring-3'

  return (
    <section>
      <PageHeader
        title="Commandes"
        description="Toutes les commandes de votre boutique, payées à la livraison."
      />

      <div className="rounded-2xl bg-white p-4 shadow-sm md:p-6">
        <div
          role="tablist"
          aria-label="Statut des commandes"
          className="mb-4 flex flex-wrap gap-2"
        >
          {[undefined, ...orderStatusTabs].map((status) => {
            const count = status ? countOf(status) : totalCount
            const selected = filters.status === status
            return (
              <button
                key={status ?? 'all'}
                type="button"
                role="tab"
                aria-selected={selected}
                onClick={() => setFilter('status', status)}
                className={cn(
                  'focus-visible:ring-ring/50 h-9 shrink-0 rounded-full px-4 text-sm font-medium whitespace-nowrap outline-none focus-visible:ring-3',
                  selected
                    ? 'bg-primary text-white'
                    : 'bg-muted/60 hover:bg-muted'
                )}
              >
                {status ? orderStatusLabels[status] : 'Toutes'}
                {count !== undefined ? ` (${count})` : ''}
              </button>
            )
          })}
        </div>

        <div role="search" className="mb-4 flex flex-wrap items-end gap-2">
          <div className="relative min-w-52 flex-1">
            <Search
              className="text-muted-foreground pointer-events-none absolute top-1/2 left-3 size-4 -translate-y-1/2"
              aria-hidden
            />
            <input
              type="search"
              aria-label="Rechercher une commande"
              placeholder="N° de commande, client, e-mail ou téléphone"
              value={filters.search}
              onChange={(event) => setFilter('q', event.target.value)}
              className="bg-muted/60 focus-visible:ring-ring/50 h-9 w-full rounded-full border-0 pr-3 pl-9 text-sm outline-none focus-visible:ring-3"
            />
          </div>
          <label className="text-muted-foreground flex items-center gap-2 text-sm">
            Du
            <input
              type="date"
              className={inputClass}
              value={filters.from ?? ''}
              max={filters.to}
              onChange={(event) => setFilter('from', event.target.value)}
            />
          </label>
          <label className="text-muted-foreground flex items-center gap-2 text-sm">
            au
            <input
              type="date"
              className={inputClass}
              value={filters.to ?? ''}
              min={filters.from}
              onChange={(event) => setFilter('to', event.target.value)}
            />
          </label>
          {hasFilters ? (
            <Button
              variant="ghost"
              className="text-destructive hover:text-destructive h-9"
              onClick={() =>
                setParams(filters.status ? { status: filters.status } : {})
              }
            >
              <RotateCcw aria-hidden />
              Réinitialiser
            </Button>
          ) : null}
        </div>

        {orders.isPending ? (
          <p
            role="status"
            className="text-muted-foreground flex items-center justify-center gap-2 py-16 text-sm"
          >
            <Loader2 className="size-4 animate-spin" aria-hidden />
            Chargement des commandes…
          </p>
        ) : orders.isError ? (
          <FormAlert>{orders.error.message}</FormAlert>
        ) : data && data.items.length === 0 ? (
          <div className="flex flex-col items-center gap-3 py-16 text-center">
            <span className="bg-muted text-muted-foreground flex size-14 items-center justify-center rounded-2xl">
              <Inbox className="size-7" aria-hidden />
            </span>
            <p className="font-semibold">
              {hasFilters || filters.status
                ? 'Aucune commande ne correspond à ces critères.'
                : 'Aucune commande pour le moment.'}
            </p>
          </div>
        ) : data ? (
          <>
            <div
              className={cn(
                'overflow-x-auto',
                orders.isPlaceholderData && 'opacity-60'
              )}
            >
              <table className="w-full text-sm">
                <thead>
                  <tr className="text-muted-foreground border-b text-left">
                    <th scope="col" className="pr-3 pb-3 font-medium">
                      Commande
                    </th>
                    <th
                      scope="col"
                      className="hidden pr-3 pb-3 font-medium sm:table-cell"
                    >
                      Date
                    </th>
                    <th scope="col" className="pr-3 pb-3 font-medium">
                      Client
                    </th>
                    <th
                      scope="col"
                      className="hidden pr-3 pb-3 text-center font-medium lg:table-cell"
                    >
                      Articles
                    </th>
                    <th
                      scope="col"
                      className="pr-4 pb-3 text-right font-medium"
                    >
                      Total
                    </th>
                    <th
                      scope="col"
                      className="hidden pr-3 pb-3 font-medium md:table-cell"
                    >
                      Paiement
                    </th>
                    <th scope="col" className="pr-3 pb-3 font-medium">
                      Statut
                    </th>
                  </tr>
                </thead>
                <tbody>
                  {data.items.map((order) => (
                    <tr key={order.number} className="border-b last:border-b-0">
                      <td className="py-3 pr-3">
                        <Link
                          to={`/dashboard/orders/${order.number}`}
                          className="text-primary font-semibold hover:underline"
                        >
                          {order.reference}
                        </Link>
                        <span className="text-muted-foreground block text-xs sm:hidden">
                          {formatDate(order.placedAt)}
                        </span>
                      </td>
                      <td className="text-muted-foreground hidden py-3 pr-3 sm:table-cell">
                        {formatDate(order.placedAt)}
                      </td>
                      <td className="py-3 pr-3">
                        <span className="block font-medium">
                          {order.customerName}
                        </span>
                        <span className="text-muted-foreground block text-xs">
                          {order.shippingCity}
                        </span>
                      </td>
                      <td className="hidden py-3 text-center tabular-nums lg:table-cell">
                        {order.itemCount}
                      </td>
                      <td className="py-3 pr-4 text-right font-semibold whitespace-nowrap tabular-nums">
                        {formatPrice(order.total)}
                      </td>
                      <td className="hidden py-3 pr-3 md:table-cell">
                        <StatusPill
                          tone={paymentStatusTones[order.paymentStatus]}
                        >
                          {paymentStatusLabels[order.paymentStatus]}
                        </StatusPill>
                      </td>
                      <td className="py-3">
                        <div className="flex w-[220px] items-center justify-between gap-2">
                          <OrderStatusPill status={order.status} />
                          <OrderRowActions
                            order={order}
                            canUpdate={canUpdate}
                          />
                        </div>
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
              itemLabel="commandes"
              onPageChange={(page) =>
                setFilter('page', page > 1 ? String(page) : undefined)
              }
            />
          </>
        ) : null}
      </div>
    </section>
  )
}

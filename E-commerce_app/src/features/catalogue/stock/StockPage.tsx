import { useState, type ReactNode } from 'react'
import { Link } from 'react-router'
import { AlertTriangle, CircleCheck, Loader2, PackageX } from 'lucide-react'
import { FormAlert } from '@/components/shared/FormAlert'
import { PageHeader } from '@/components/shared/PageHeader'
import { Pagination } from '@/components/shared/Pagination'
import { StatusPill } from '@/components/shared/StatusPill'
import { cn } from '@/lib/utils'
import { stockLevelLabels, stockLevelTones } from '../products/product-labels'
import {
  useStockAlerts,
  useStockSummary,
  type AlertListParams,
} from './stock-api'
import { StockMovementButton } from './ProductStockHistory'

const PAGE_SIZE = 20

type Level = AlertListParams['level']

/** Stock alerts (US-017): products and variants at or below their alert threshold, the lowest first. */
export function StockPage() {
  const [level, setLevel] = useState<Level>()
  const [page, setPage] = useState(1)
  const summary = useStockSummary()
  const alerts = useStockAlerts({ level, page, pageSize: PAGE_SIZE })
  const data = alerts.data

  const tabs: { value: Level; label: string; count?: number }[] = [
    {
      value: undefined,
      label: 'Toutes les alertes',
      count: summary.data
        ? summary.data.lowCount + summary.data.outOfStockCount
        : undefined,
    },
    { value: 'Low', label: 'Stock faible', count: summary.data?.lowCount },
    {
      value: 'OutOfStock',
      label: 'Rupture',
      count: summary.data?.outOfStockCount,
    },
  ]

  return (
    <section>
      <PageHeader
        title="Stock"
        description="Produits et variantes à réapprovisionner. Le seuil d'alerte se règle sur chaque produit."
      />

      <div className="mb-6 grid gap-4 sm:grid-cols-2">
        <KpiCard
          label="Stock faible"
          value={summary.data?.lowCount}
          icon={<AlertTriangle className="size-6" aria-hidden />}
          className="bg-amber-100 text-amber-700"
        />
        <KpiCard
          label="En rupture"
          value={summary.data?.outOfStockCount}
          icon={<PackageX className="size-6" aria-hidden />}
          className="bg-[#FCD7D4] text-[#C4261A]"
        />
      </div>

      <div className="rounded-2xl bg-white p-4 shadow-sm md:p-6">
        <div
          role="tablist"
          aria-label="Niveau d'alerte"
          className="mb-4 flex flex-wrap gap-2"
        >
          {tabs.map((tab) => (
            <button
              key={tab.label}
              type="button"
              role="tab"
              aria-selected={level === tab.value}
              onClick={() => {
                setLevel(tab.value)
                setPage(1)
              }}
              className={cn(
                'focus-visible:ring-ring/50 h-9 rounded-full px-4 text-sm font-medium outline-none focus-visible:ring-3',
                level === tab.value
                  ? 'bg-primary text-white'
                  : 'bg-muted/60 hover:bg-muted'
              )}
            >
              {tab.label}
              {tab.count !== undefined ? ` (${tab.count})` : ''}
            </button>
          ))}
        </div>

        {alerts.isPending ? (
          <p
            role="status"
            className="text-muted-foreground flex items-center justify-center gap-2 py-16 text-sm"
          >
            <Loader2 className="size-4 animate-spin" aria-hidden />
            Chargement des alertes…
          </p>
        ) : alerts.isError ? (
          <FormAlert>{alerts.error.message}</FormAlert>
        ) : data && data.items.length === 0 ? (
          <div className="flex flex-col items-center gap-3 py-16 text-center">
            <span className="flex size-14 items-center justify-center rounded-2xl bg-[#CCF0EB] text-[#00866F]">
              <CircleCheck className="size-7" aria-hidden />
            </span>
            <p className="font-semibold">
              Aucune alerte : votre stock est suffisant.
            </p>
          </div>
        ) : data ? (
          <>
            <div
              className={cn(
                'overflow-x-auto',
                alerts.isPlaceholderData && 'opacity-60'
              )}
            >
              <table className="w-full text-sm">
                <thead>
                  <tr className="text-muted-foreground border-b text-left">
                    <th scope="col" className="pb-3 font-medium">
                      Produit
                    </th>
                    <th
                      scope="col"
                      className="hidden pb-3 font-medium md:table-cell"
                    >
                      Référence
                    </th>
                    <th scope="col" className="pb-3 text-center font-medium">
                      Stock
                    </th>
                    <th
                      scope="col"
                      className="hidden pb-3 text-center font-medium sm:table-cell"
                    >
                      Seuil
                    </th>
                    <th scope="col" className="pb-3">
                      <span className="sr-only">Actions</span>
                    </th>
                  </tr>
                </thead>
                <tbody>
                  {data.items.map((alert) => (
                    <tr
                      key={`${alert.productId}-${alert.variantId ?? 'p'}`}
                      className="border-b last:border-b-0"
                    >
                      <td className="py-3 pr-3">
                        <Link
                          to={`/dashboard/products/${alert.productId}`}
                          className="hover:text-primary font-semibold"
                        >
                          {alert.productName}
                        </Link>
                        {alert.variantLabel ? (
                          <span className="text-muted-foreground block text-xs">
                            {alert.variantLabel}
                          </span>
                        ) : null}
                      </td>
                      <td className="text-muted-foreground hidden py-3 md:table-cell">
                        {alert.sku}
                      </td>
                      <td className="py-3 text-center">
                        <div className="flex flex-col items-center gap-1">
                          <span className="font-semibold tabular-nums">
                            {alert.stockQuantity}
                          </span>
                          <StatusPill tone={stockLevelTones[alert.level]}>
                            {stockLevelLabels[alert.level]}
                          </StatusPill>
                        </div>
                      </td>
                      <td className="text-muted-foreground hidden py-3 text-center tabular-nums sm:table-cell">
                        {alert.lowStockThreshold}
                      </td>
                      <td className="py-3 pl-2 text-right">
                        <StockMovementButton
                          productId={alert.productId}
                          preset={{ type: 'In', variantId: alert.variantId }}
                          label="Réapprovisionner"
                        />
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
              itemLabel="alertes"
              onPageChange={setPage}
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
    <div className="flex items-start justify-between rounded-2xl bg-white p-5 shadow-sm">
      <div className="space-y-2">
        <p className="text-muted-foreground text-sm font-medium">{label}</p>
        <p className="text-3xl font-bold tabular-nums">{value ?? '—'}</p>
      </div>
      <span
        className={cn(
          'flex size-12 items-center justify-center rounded-2xl',
          className
        )}
      >
        {icon}
      </span>
    </div>
  )
}

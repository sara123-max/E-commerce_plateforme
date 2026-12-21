import { useMemo, useState } from 'react'
import { CalendarDays } from 'lucide-react'
import { FormAlert } from '@/components/shared/FormAlert'
import { useSession } from '@/features/auth/session/use-session'
import { useCan } from '@/features/auth/session/use-can'
import { roleLabels } from '@/features/auth/api/types'
import { Permissions } from '@/lib/permissions'
import { cn } from '@/lib/utils'
import {
  useDashboardKpis,
  useDashboardToday,
  useLoyalCustomers,
  useMostViewedProducts,
  useSalesChart,
  useTopProducts,
} from '../dashboard-api'
import {
  chartRange,
  chartScaleLabels,
  formatPeriod,
  periodLength,
  periodPresetLabels,
  presetRange,
  type ChartScale,
  type PeriodPreset,
} from '../dashboard-period'
import {
  KpiCards,
  Loading,
  LoyalCustomersTable,
  MostViewedList,
  Panel,
  TodayHeader,
  TopProductsList,
} from '../DashboardSections'
import { SalesChart } from '../SalesChart'

/** The API refuses periods longer than 5 years. */
const MAX_DAYS = 1830

/**
 * Merchant dashboard (US-052…054, D36, D51): today in real time, the period's figures against the previous period,
 * the most viewed products, the most loyal customers, the sales chart and the best sellers. Everything comes from
 * the shop's stored data; members without dashboard.view (no revenue) get a simple welcome.
 */
export function DashboardHomePage() {
  const session = useSession()
  const canView = useCan(Permissions.DashboardView)
  if (session.status !== 'authenticated' || !session.session.store) {
    return null
  }
  const { user, store } = session.session

  return (
    <section className="space-y-6">
      <div>
        <h1 className="text-2xl font-bold tracking-tight md:text-[1.75rem]">
          Bonjour {user.fullName}
        </h1>
        <p className="text-muted-foreground text-sm">
          {store.name} ·{' '}
          {store.role ? roleLabels[store.role] : 'Support plateforme'}
        </p>
      </div>
      {canView ? (
        <Analytics />
      ) : (
        <div className="rounded-2xl border border-slate-200/80 bg-white p-6 text-sm text-slate-600 shadow-sm">
          Bienvenue dans le tableau de bord de {store.name}. Utilisez le menu
          pour accéder aux modules de votre rôle.
        </div>
      )}
    </section>
  )
}

function Analytics() {
  const [preset, setPreset] = useState<PeriodPreset>('30d')
  const [custom, setCustom] = useState(() => presetRange('30d'))
  const [compare, setCompare] = useState(true)

  const customError =
    custom.from > custom.to
      ? 'La date de fin doit être après la date de début.'
      : periodLength(custom.from, custom.to) > MAX_DAYS
        ? 'La période est limitée à 5 ans.'
        : null
  const [lastValid, setLastValid] = useState(() => presetRange('30d'))

  const period = useMemo(() => {
    if (preset !== 'custom') return presetRange(preset)
    return customError ? lastValid : custom
  }, [preset, custom, customError, lastValid])

  // The delivered-orders chart has its own switch: the last 12 weeks or the last 12 months.
  const [scale, setScale] = useState<ChartScale>('Week')
  const chartPeriod = useMemo(() => chartRange(scale), [scale])

  const today = useDashboardToday()
  const kpis = useDashboardKpis(period)
  const sales = useSalesChart(chartPeriod, scale)
  const viewed = useMostViewedProducts(period)
  const loyal = useLoyalCustomers()
  const top = useTopProducts(period)

  function changeCustom(next: { from: string; to: string }) {
    setCustom(next)
    if (
      next.from &&
      next.to &&
      next.from <= next.to &&
      periodLength(next.from, next.to) <= MAX_DAYS
    ) {
      setLastValid(next)
    }
  }

  return (
    <>
      <TodayHeader
        today={today.data}
        pending={today.isPending}
        error={today.error}
      />

      <div className="flex flex-wrap items-center justify-between gap-3 rounded-2xl border border-slate-200/80 bg-white px-4 py-3 shadow-sm">
        <div className="flex flex-wrap items-center gap-2">
          <span className="flex items-center gap-1.5 text-sm font-medium text-slate-500">
            <CalendarDays className="size-4" aria-hidden />
            Période :
          </span>
          <div
            role="radiogroup"
            aria-label="Période"
            className="inline-flex flex-wrap gap-1 rounded-lg bg-slate-100 p-1"
          >
            {(Object.keys(periodPresetLabels) as PeriodPreset[]).map((key) => (
              <button
                key={key}
                type="button"
                role="radio"
                aria-checked={preset === key}
                onClick={() => setPreset(key)}
                className={cn(
                  'focus-visible:ring-ring/50 rounded-md px-3 py-1.5 text-sm outline-none focus-visible:ring-3',
                  preset === key
                    ? 'bg-[var(--dash-pill-bg)] font-semibold text-[var(--dash-pill-ink)] shadow-sm'
                    : 'font-medium text-slate-600 hover:text-slate-900'
                )}
              >
                {periodPresetLabels[key]}
              </button>
            ))}
          </div>
          {preset === 'custom' ? (
            <div className="flex flex-wrap items-center gap-2 text-sm">
              <label className="flex items-center gap-1.5">
                Du
                <input
                  type="date"
                  value={custom.from}
                  max={custom.to || undefined}
                  onChange={(event) =>
                    changeCustom({ ...custom, from: event.target.value })
                  }
                  className="h-8 rounded-md border px-2"
                />
              </label>
              <label className="flex items-center gap-1.5">
                au
                <input
                  type="date"
                  value={custom.to}
                  min={custom.from || undefined}
                  onChange={(event) =>
                    changeCustom({ ...custom, to: event.target.value })
                  }
                  className="h-8 rounded-md border px-2"
                />
              </label>
            </div>
          ) : null}
        </div>
        <label className="flex cursor-pointer items-center gap-2.5 text-sm font-medium text-slate-700 select-none">
          <input
            type="checkbox"
            checked={compare}
            onChange={(event) => setCompare(event.target.checked)}
            className="peer sr-only"
          />
          <span
            aria-hidden
            className="peer-focus-visible:ring-ring/50 peer-checked:bg-primary relative h-5 w-9 rounded-full bg-slate-200 transition-colors peer-focus-visible:ring-3 after:absolute after:top-0.5 after:left-0.5 after:size-4 after:rounded-full after:bg-white after:shadow-sm after:transition-transform peer-checked:after:translate-x-4"
          />
          Comparer à la période précédente
        </label>
      </div>
      {preset === 'custom' && customError ? (
        <FormAlert>{customError}</FormAlert>
      ) : null}
      <p className="-mt-3 text-sm text-slate-500">
        {formatPeriod(period.from, period.to)}
        {compare && kpis.data
          ? ` · comparé à : ${formatPeriod(kpis.data.previous.from, kpis.data.previous.to)}`
          : ''}
      </p>

      {kpis.isPending ? (
        <Loading>Chargement des chiffres…</Loading>
      ) : kpis.isError ? (
        <FormAlert>{kpis.error.message}</FormAlert>
      ) : (
        <div className={cn(kpis.isPlaceholderData && 'opacity-60')}>
          <KpiCards kpis={kpis.data} compare={compare} />
        </div>
      )}

      <div className="grid gap-6 lg:grid-cols-2">
        <Panel
          title="Produits les plus vus"
          description="Vues uniques des pages produit sur la période"
          aside={
            viewed.data ? (
              <p className="text-right text-xs text-slate-400">
                Total
                <span className="block text-base font-bold text-slate-900 tabular-nums">
                  {viewed.data.totalViews.toLocaleString('fr-FR')} vues
                </span>
              </p>
            ) : null
          }
        >
          {viewed.isPending ? (
            <Loading>Chargement…</Loading>
          ) : viewed.isError ? (
            <FormAlert>{viewed.error.message}</FormAlert>
          ) : (
            <MostViewedList data={viewed.data} />
          )}
        </Panel>

        <Panel
          title="Clients les plus fidèles"
          description="Classés par commandes livrées, puis par montant dépensé"
        >
          {loyal.isPending ? (
            <Loading>Chargement…</Loading>
          ) : loyal.isError ? (
            <FormAlert>{loyal.error.message}</FormAlert>
          ) : (
            <LoyalCustomersTable customers={loyal.data} />
          )}
        </Panel>
      </div>

      <Panel
        title="Chiffre d'affaires"
        description={
          scale === 'Week'
            ? 'Commandes livrées par semaine, sur les 12 dernières semaines'
            : 'Commandes livrées par mois, sur les 12 derniers mois'
        }
        aside={
          <div
            role="radiogroup"
            aria-label="Échelle du graphique"
            className="inline-flex gap-1 rounded-lg bg-slate-100 p-1"
          >
            {(Object.keys(chartScaleLabels) as ChartScale[]).map((key) => (
              <button
                key={key}
                type="button"
                role="radio"
                aria-checked={scale === key}
                onClick={() => setScale(key)}
                className={cn(
                  'focus-visible:ring-ring/50 rounded-md px-3 py-1.5 text-sm outline-none focus-visible:ring-3',
                  scale === key
                    ? 'bg-[var(--dash-pill-bg)] font-semibold text-[var(--dash-pill-ink)] shadow-sm'
                    : 'font-medium text-slate-600 hover:text-slate-900'
                )}
              >
                {chartScaleLabels[key]}
              </button>
            ))}
          </div>
        }
      >
        {sales.isPending ? (
          <Loading>Chargement du graphique…</Loading>
        ) : sales.isError ? (
          <FormAlert>{sales.error.message}</FormAlert>
        ) : (
          <SalesChart
            points={sales.data.points}
            granularity={sales.data.granularity}
          />
        )}
      </Panel>

      <Panel
        title="Meilleures ventes"
        description="Articles vendus dans les commandes livrées sur la période"
      >
        {top.isPending ? (
          <Loading>Chargement…</Loading>
        ) : top.isError ? (
          <FormAlert>{top.error.message}</FormAlert>
        ) : (
          <TopProductsList products={top.data} />
        )}
      </Panel>
    </>
  )
}

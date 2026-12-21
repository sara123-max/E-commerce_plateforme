import { useId, type CSSProperties, type ReactNode } from 'react'
import { Link } from 'react-router'
import {
  ArrowDownRight,
  ArrowUpRight,
  Eye,
  Loader2,
  Minus,
  Star,
  Trophy,
  Users,
} from 'lucide-react'
import { formatDate } from '@/features/orders/order-labels'
import { formatPrice } from '@/lib/money'
import { cn } from '@/lib/utils'
import type {
  DashboardKpis,
  DashboardToday,
  LoyalCustomer,
  MostViewedProducts,
  TopProduct,
} from './dashboard-api'
import { formatChange, percentChange } from './dashboard-period'

const timeFormatter = new Intl.DateTimeFormat('fr-FR', {
  hour: '2-digit',
  minute: '2-digit',
})

export function Panel({
  title,
  description,
  aside,
  children,
  className,
}: {
  title: string
  description?: string
  aside?: ReactNode
  children: ReactNode
  className?: string
}) {
  return (
    <section
      aria-label={title}
      className={cn(
        'rounded-2xl border border-slate-200/80 bg-white p-5 shadow-sm md:p-6',
        className
      )}
    >
      <div className="mb-5 flex flex-wrap items-start justify-between gap-3">
        <div>
          <h2 className="text-base font-bold tracking-tight">{title}</h2>
          {description ? (
            <p className="text-muted-foreground mt-0.5 text-sm">
              {description}
            </p>
          ) : null}
        </div>
        {aside}
      </div>
      {children}
    </section>
  )
}

export function Loading({ children }: { children: ReactNode }) {
  return (
    <p
      role="status"
      className="text-muted-foreground flex items-center justify-center gap-2 py-10 text-sm"
    >
      <Loader2 className="size-4 animate-spin" aria-hidden />
      {children}
    </p>
  )
}

export function Empty({
  icon: Icon,
  children,
}: {
  icon: typeof Eye
  children: ReactNode
}) {
  return (
    <div className="flex flex-col items-center gap-3 py-10 text-center">
      <span className="flex size-12 items-center justify-center rounded-2xl bg-[var(--dash-soft)] text-[var(--dash-soft-ink)]">
        <Icon className="size-6" aria-hidden />
      </span>
      <p className="text-muted-foreground max-w-sm text-sm">{children}</p>
    </div>
  )
}

/** "+12 %" in green, "−5 %" in red, "—" without a base. */
export function ChangeBadge({
  change,
  onDark = false,
}: {
  change: number | null
  /** On the dark "today" header: translucent colours. */
  onDark?: boolean
}) {
  if (change === null) {
    return (
      <span
        className={cn(
          'inline-flex items-center rounded-md px-1.5 py-0.5 text-xs font-semibold',
          onDark ? 'bg-white/10 text-white/70' : 'bg-slate-100 text-slate-500'
        )}
        title="Pas de valeur sur la période précédente"
      >
        —
      </span>
    )
  }
  const up = change > 0
  const down = change < 0
  const Icon = up ? ArrowUpRight : down ? ArrowDownRight : Minus
  return (
    <span
      className={cn(
        'inline-flex shrink-0 items-center gap-0.5 rounded-md px-1.5 py-0.5 text-xs font-semibold whitespace-nowrap tabular-nums',
        up &&
          (onDark
            ? 'bg-emerald-400/15 text-emerald-300'
            : 'bg-emerald-50 text-emerald-700'),
        down &&
          (onDark
            ? 'bg-rose-400/15 text-rose-300'
            : 'bg-rose-50 text-rose-700'),
        !up &&
          !down &&
          (onDark ? 'bg-white/10 text-white/70' : 'bg-slate-100 text-slate-600')
      )}
    >
      <Icon className="size-3" aria-hidden />
      {formatChange(change)}
    </span>
  )
}

/** The dark "right now" header, in the dashboard theme's colour (D54): visitors now, today's visits, orders and ordered amount vs yesterday. */
export function TodayHeader({
  today,
  pending,
  error,
}: {
  today?: DashboardToday
  pending: boolean
  error?: Error | null
}) {
  return (
    <section
      aria-label="Aujourd'hui"
      className="rounded-2xl p-5 text-white shadow-lg shadow-slate-900/10 md:p-6"
      style={{ backgroundImage: 'var(--dash-hero)' }}
    >
      <div className="mb-5 flex flex-wrap items-center justify-between gap-3">
        <h2 className="flex items-center gap-2 text-base font-semibold text-white">
          <span className="relative flex size-2.5">
            <span className="absolute inline-flex size-full animate-ping rounded-full bg-emerald-400 opacity-60" />
            <span className="relative inline-flex size-2.5 rounded-full bg-emerald-400" />
          </span>
          Aujourd'hui en direct
        </h2>
        {today ? (
          <p className="rounded-lg border border-white/15 bg-white/10 px-3 py-1 text-xs text-white/80">
            Mis à jour à {timeFormatter.format(new Date(today.measuredAt))}
          </p>
        ) : null}
      </div>

      {pending ? (
        <p role="status" className="flex items-center gap-2 py-6 text-sm">
          <Loader2 className="size-4 animate-spin" aria-hidden />
          Chargement…
        </p>
      ) : error || !today ? (
        <p className="py-6 text-sm">
          {error?.message ?? 'Chiffres indisponibles.'}
        </p>
      ) : (
        <dl className="grid gap-4 sm:grid-cols-2 xl:grid-cols-4">
          <LiveTile
            label="Visiteurs en ce moment"
            value={today.visitorsNow.toLocaleString('fr-FR')}
            badge={
              <span className="inline-flex shrink-0 items-center gap-1 rounded-full bg-emerald-400/15 px-2 py-0.5 text-[11px] font-semibold whitespace-nowrap text-emerald-300">
                <span className="size-1.5 rounded-full bg-emerald-400" />
                EN DIRECT
              </span>
            }
            caption={`Vus dans les ${today.liveWindowMinutes} dernières minutes`}
            graphic={<LiveBars />}
          />
          <LiveTile
            label="Visites aujourd'hui"
            value={today.visits.toLocaleString('fr-FR')}
            badge={
              <ChangeBadge
                onDark
                change={percentChange(today.visits, today.visitsYesterday)}
              />
            }
            caption={`Contre ${today.visitsYesterday.toLocaleString('fr-FR')} hier à la même heure`}
            graphic={
              <TrendLine
                current={today.visits}
                previous={today.visitsYesterday}
              />
            }
          />
          <LiveTile
            label="Commandes aujourd'hui"
            value={today.orders.toLocaleString('fr-FR')}
            badge={
              <ChangeBadge
                onDark
                change={percentChange(today.orders, today.ordersYesterday)}
              />
            }
            caption={`Contre ${today.ordersYesterday.toLocaleString('fr-FR')} hier (toute la journée)`}
            graphic={
              <TrendLine
                current={today.orders}
                previous={today.ordersYesterday}
              />
            }
          />
          <LiveTile
            label="Montant commandé aujourd'hui"
            value={formatPrice(today.orderedAmount)}
            badge={
              <ChangeBadge
                onDark
                change={percentChange(
                  today.orderedAmount,
                  today.orderedAmountYesterday
                )}
              />
            }
            caption={`Contre ${formatPrice(today.orderedAmountYesterday)} hier (toute la journée)`}
            graphic={
              <TrendLine
                current={today.orderedAmount}
                previous={today.orderedAmountYesterday}
              />
            }
          />
        </dl>
      )}
    </section>
  )
}

function LiveTile({
  label,
  value,
  badge,
  caption,
  graphic,
}: {
  label: string
  value: string
  badge: ReactNode
  caption: string
  graphic: ReactNode
}) {
  return (
    <div className="rounded-xl border border-white/15 bg-white/[0.07] p-4 backdrop-blur-sm">
      <dt className="flex items-start justify-between gap-2 text-xs font-medium tracking-wide text-white/75 uppercase">
        {label}
        {badge}
      </dt>
      <dd>
        <div className="mt-2 flex flex-wrap items-end justify-between gap-x-3 gap-y-2">
          <p className="text-[1.75rem] leading-none font-bold whitespace-nowrap text-white tabular-nums">
            {value}
          </p>
          {graphic}
        </div>
        <p className="mt-2 text-xs text-white/65">{caption}</p>
      </dd>
    </div>
  )
}

/**
 * Small decorative curve showing the DIRECTION against yesterday: rising in the theme's light colour when it went
 * up, falling red when it went down, flat grey when equal. Its shape is an icon, not real hour-by-hour data (the figures are in the tile).
 */
function TrendLine({
  current,
  previous,
}: {
  current: number
  previous: number
}) {
  const direction =
    current > previous ? 'up' : current < previous ? 'down' : 'flat'
  const id = useId()
  const color = {
    up: 'var(--dash-spark)',
    down: '#FCA5A5',
    flat: '#CBD5E1',
  }[direction]
  const points = {
    up: 'M0 32 L14 27 L28 29 L42 20 L56 23 L70 12 L84 15 L96 6',
    down: 'M0 6 L14 11 L28 9 L42 18 L56 15 L70 26 L84 23 L96 32',
    flat: 'M0 20 L14 18 L28 21 L42 19 L56 21 L70 19 L84 20 L96 20',
  }[direction]
  const endY = { up: 6, down: 32, flat: 20 }[direction]
  return (
    <svg
      viewBox="0 0 96 40"
      className="h-10 w-24 shrink-0"
      fill="none"
      aria-hidden
      data-trend={direction}
    >
      <defs>
        <linearGradient id={id} x1="0" y1="0" x2="0" y2="1">
          <stop offset="0%" style={{ stopColor: color, stopOpacity: 0.35 }} />
          <stop offset="100%" style={{ stopColor: color, stopOpacity: 0 }} />
        </linearGradient>
      </defs>
      <path d={`${points} L96 40 L0 40 Z`} fill={`url(#${id})`} />
      <path
        d={points}
        style={{ stroke: color }}
        strokeWidth="2"
        strokeLinecap="round"
        strokeLinejoin="round"
      />
      <circle cx="96" cy={endY} r="2.5" style={{ fill: color }} />
    </svg>
  )
}

/** Small decorative bars for the live visitors tile (an icon, not data). */
function LiveBars() {
  const bars = [
    'h-3 opacity-35',
    'h-5 opacity-45',
    'h-4 opacity-55',
    'h-7 opacity-70',
    'h-6 opacity-80',
    'h-8',
  ]
  return (
    <span aria-hidden className="flex h-9 shrink-0 items-end gap-1 pb-0.5">
      {bars.map((bar, index) => (
        <span
          key={index}
          className={cn('w-1.5 rounded-t bg-[var(--dash-spark)]', bar)}
        />
      ))}
    </span>
  )
}

/** The period's figures, with the previous period when "compare" is on. */
export function KpiCards({
  kpis,
  compare,
}: {
  kpis: DashboardKpis
  compare: boolean
}) {
  const cards: {
    label: string
    hint: string
    value: string
    previous: string
    change: number | null
  }[] = [
    {
      label: "Chiffre d'affaires",
      hint: 'Commandes livrées sur la période',
      value: formatPrice(kpis.revenue),
      previous: formatPrice(kpis.previous.revenue),
      change: kpis.changes.revenue,
    },
    {
      label: 'Commandes',
      hint: 'Passées sur la période, annulées exclues',
      value: kpis.orders.toLocaleString('fr-FR'),
      previous: kpis.previous.orders.toLocaleString('fr-FR'),
      change: kpis.changes.orders,
    },
    {
      label: 'Produits vendus',
      hint: 'Articles des commandes livrées',
      value: kpis.productsSold.toLocaleString('fr-FR'),
      previous: kpis.previous.productsSold.toLocaleString('fr-FR'),
      change: kpis.changes.productsSold,
    },
    {
      label: 'Nouveaux clients',
      hint: `${kpis.customers.toLocaleString('fr-FR')} clients au total`,
      value: kpis.newCustomers.toLocaleString('fr-FR'),
      previous: kpis.previous.newCustomers.toLocaleString('fr-FR'),
      change: kpis.changes.newCustomers,
    },
    {
      label: 'Visites',
      hint: 'Visiteurs de la boutique, un par jour',
      value: kpis.visits.toLocaleString('fr-FR'),
      previous: kpis.previous.visits.toLocaleString('fr-FR'),
      change: kpis.changes.visits,
    },
  ]

  return (
    <dl className="grid gap-4 sm:grid-cols-2 lg:grid-cols-3 xl:grid-cols-5">
      {cards.map((card) => (
        <div
          key={card.label}
          className="rounded-2xl border border-slate-200/80 bg-white p-4 shadow-sm"
        >
          <dt className="flex items-center justify-between gap-2 text-sm font-medium text-slate-500">
            {card.label}
            {compare ? <ChangeBadge change={card.change} /> : null}
          </dt>
          <dd>
            <p className="mt-2 text-xl font-bold tabular-nums">{card.value}</p>
            <p className="mt-1 text-xs text-slate-400">
              {compare ? `Période précédente : ${card.previous}` : card.hint}
            </p>
          </dd>
        </div>
      ))}
    </dl>
  )
}

export function MostViewedList({ data }: { data: MostViewedProducts }) {
  if (data.products.length === 0) {
    return (
      <Empty icon={Eye}>
        Aucune page produit vue sur cette période. Les vues sont comptées à
        chaque visite d'une page produit de votre boutique.
      </Empty>
    )
  }
  const max = Math.max(...data.products.map((p) => p.views))
  return (
    <ol className="space-y-4">
      {data.products.map((product, index) => (
        <li key={product.productId}>
          <div className="mb-1.5 flex items-center justify-between gap-3 text-sm">
            <span className="flex min-w-0 items-center gap-2">
              <Link
                to={`/dashboard/products/${product.productId}`}
                className="truncate font-medium hover:underline"
              >
                {product.name}
              </Link>
              {index === 0 ? (
                <span className="inline-flex shrink-0 items-center gap-1 rounded bg-[var(--dash-soft)] px-1.5 py-0.5 text-[10px] font-semibold text-[var(--dash-soft-ink)]">
                  <Star className="size-3" aria-hidden />
                  Le plus vu
                </span>
              ) : null}
            </span>
            <span className="flex shrink-0 items-center gap-3">
              <span className="hidden text-xs text-slate-400 sm:inline">
                {formatPrice(product.promoPrice ?? product.price)}
              </span>
              <span className="font-bold tabular-nums">
                {product.views.toLocaleString('fr-FR')}
                <span className="sr-only"> vues</span>
              </span>
            </span>
          </div>
          <div className="h-2.5 overflow-hidden rounded-full bg-slate-100">
            <div
              className="h-full rounded-full"
              style={{
                width: `${Math.max(6, (product.views / max) * 100)}%`,
                backgroundImage: 'var(--dash-bar)',
              }}
            />
          </div>
        </li>
      ))}
    </ol>
  )
}

/** How far ranks 1 to 4 drift from the theme colour toward the teal tint
 *  (subtle: rank 1 is pure blue, rank 4 a blue-teal). Rank 5+ badges stay grey. */
const rankDrift = [0, 14, 28, 42]

const mix = (from: string, to: string, percent: number) =>
  `color-mix(in oklab, ${from} ${100 - percent}%, ${to})`

function rankBadgeStyle(index: number): CSSProperties | undefined {
  const drift = rankDrift[index]
  return drift === undefined
    ? undefined
    : {
        backgroundColor: mix('var(--primary)', 'var(--rank-tint)', drift),
        color: 'var(--primary-foreground)',
      }
}

function rankAvatarStyle(index: number): CSSProperties {
  const drift = rankDrift[Math.min(index, rankDrift.length - 1)]
  return {
    backgroundColor: mix('var(--dash-soft)', 'var(--rank-tint-soft)', drift),
    color: mix('var(--dash-soft-ink)', 'var(--rank-tint-ink)', drift),
  }
}

export function LoyalCustomersTable({
  customers,
}: {
  customers: LoyalCustomer[]
}) {
  if (customers.length === 0) {
    return (
      <Empty icon={Users}>
        Vos clients les plus fidèles apparaîtront ici dès leurs premières
        commandes livrées.
      </Empty>
    )
  }
  return (
    <div className="-mx-2 overflow-x-auto px-2">
      <table className="w-full text-sm">
        <caption className="sr-only">Clients les plus fidèles</caption>
        <thead>
          <tr className="border-b text-left text-xs font-semibold tracking-wide text-slate-400 uppercase">
            <th scope="col" className="w-8 py-2 pr-2">
              #
            </th>
            <th scope="col" className="px-2 py-2">
              Client
            </th>
            <th scope="col" className="px-2 py-2 text-center">
              Commandes
            </th>
            <th scope="col" className="px-2 py-2 text-right">
              Total dépensé
            </th>
            <th scope="col" className="py-2 pl-2 text-right">
              Dernière commande
            </th>
          </tr>
        </thead>
        <tbody className="divide-y divide-slate-100">
          {customers.map((customer, index) => (
            <tr key={customer.customerId} className="hover:bg-slate-50/80">
              <td className="py-3 pr-2">
                <span
                  className={cn(
                    'inline-flex size-6 items-center justify-center rounded-md text-xs font-bold',
                    index >= rankDrift.length && 'bg-slate-100 text-slate-600'
                  )}
                  style={rankBadgeStyle(index)}
                >
                  {index + 1}
                </span>
              </td>
              <td className="px-2 py-3">
                <div className="flex items-center gap-2.5">
                  <span
                    aria-hidden
                    className="flex size-8 shrink-0 items-center justify-center rounded-full text-xs font-semibold"
                    style={rankAvatarStyle(index)}
                  >
                    {initials(customer.fullName)}
                  </span>
                  <div className="min-w-0">
                    <Link
                      to={`/dashboard/customers/${customer.customerId}`}
                      className="block truncate font-semibold hover:underline"
                    >
                      {customer.fullName}
                    </Link>
                    <p className="truncate text-xs text-slate-400">
                      {customer.city ?? customer.email ?? customer.phone ?? ''}
                    </p>
                  </div>
                </div>
              </td>
              <td className="px-2 py-3 text-center tabular-nums">
                <span className="rounded-full bg-slate-100 px-2 py-0.5 font-semibold">
                  {customer.deliveredOrders}
                </span>
              </td>
              <td className="px-2 py-3 text-right font-semibold whitespace-nowrap tabular-nums">
                {formatPrice(customer.totalSpent)}
              </td>
              <td className="py-3 pl-2 text-right text-xs whitespace-nowrap text-slate-500">
                {formatDate(customer.lastOrderAt)}
              </td>
            </tr>
          ))}
        </tbody>
      </table>
    </div>
  )
}

export function TopProductsList({ products }: { products: TopProduct[] }) {
  if (products.length === 0) {
    return (
      <Empty icon={Trophy}>
        Aucune commande livrée sur cette période : vos meilleures ventes
        apparaîtront ici.
      </Empty>
    )
  }
  const max = Math.max(...products.map((p) => p.quantitySold), 1)
  return (
    <ol className="divide-y divide-slate-100">
      {products.map((product, index) => (
        <li
          key={product.productId ?? product.sku}
          className="flex items-center gap-3 py-3 text-sm"
        >
          <span
            className={cn(
              'flex size-7 shrink-0 items-center justify-center rounded-full text-xs font-bold',
              index < 3
                ? 'bg-primary text-primary-foreground'
                : 'bg-[var(--dash-soft)] text-[var(--dash-soft-ink)]'
            )}
          >
            {index + 1}
          </span>
          <div className="min-w-0 flex-1">
            {product.productId && product.stillInCatalogue ? (
              <Link
                to={`/dashboard/products/${product.productId}`}
                className="block truncate font-medium hover:underline"
              >
                {product.name}
              </Link>
            ) : (
              <p className="truncate font-medium">
                {product.name}{' '}
                <span className="text-xs font-normal text-slate-400">
                  (supprimé)
                </span>
              </p>
            )}
            <p className="text-xs text-slate-400">{product.sku}</p>
            <div className="mt-1.5 h-1.5 overflow-hidden rounded-full bg-slate-100">
              <div
                className="h-full rounded-full"
                style={{
                  width: `${Math.max(6, (product.quantitySold / max) * 100)}%`,
                  backgroundImage: 'var(--dash-bar)',
                }}
              />
            </div>
          </div>
          <div className="text-right">
            <p className="font-semibold tabular-nums">
              {product.quantitySold.toLocaleString('fr-FR')} vendus
            </p>
            <p className="text-xs text-slate-400 tabular-nums">
              {formatPrice(product.revenue)}
            </p>
          </div>
        </li>
      ))}
    </ol>
  )
}

function initials(fullName: string) {
  const parts = fullName.trim().split(/\s+/).filter(Boolean)
  const letters =
    parts.length > 1 ? parts[0][0] + parts[parts.length - 1][0] : parts[0]?.[0]
  return (letters ?? '?').toUpperCase()
}

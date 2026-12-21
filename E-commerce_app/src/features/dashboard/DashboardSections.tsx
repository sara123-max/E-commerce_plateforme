import { useId, type ReactNode } from 'react'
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
      <span className="flex size-12 items-center justify-center rounded-2xl bg-[#D9E1F1] text-[#31487A]">
        <Icon className="size-6" aria-hidden />
      </span>
      <p className="text-muted-foreground max-w-sm text-sm">{children}</p>
    </div>
  )
}

/** "+12 %" in green, "−5 %" in red, "—" without a base. */
export function ChangeBadge({ change }: { change: number | null }) {
  if (change === null) {
    return (
      <span
        className="inline-flex items-center rounded-md bg-slate-100 px-1.5 py-0.5 text-xs font-semibold text-slate-500"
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
        up && 'bg-emerald-50 text-emerald-700',
        down && 'bg-rose-50 text-rose-700',
        !up && !down && 'bg-slate-100 text-slate-600'
      )}
    >
      <Icon className="size-3" aria-hidden />
      {formatChange(change)}
    </span>
  )
}

/** The soft light grey "right now" header, lit softly on both sides: visitors now, today's visits, orders and ordered amount vs yesterday. */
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
      className="rounded-2xl border border-slate-200/80 bg-[linear-gradient(90deg,#F3F5F7_0%,#E6EAEE_16%,#E2E6EB_50%,#E6EAEE_84%,#F3F5F7_100%)] p-5 text-[#1E2E4F] shadow-[inset_0_1px_0_rgba(255,255,255,0.9)] shadow-sm md:p-6"
    >
      <div className="mb-5 flex flex-wrap items-center justify-between gap-3">
        <h2 className="flex items-center gap-2 text-base font-semibold text-[#192338]">
          <span className="relative flex size-2.5">
            <span className="absolute inline-flex size-full animate-ping rounded-full bg-[#31487A] opacity-50" />
            <span className="relative inline-flex size-2.5 rounded-full bg-[#31487A]" />
          </span>
          Aujourd'hui en direct
        </h2>
        {today ? (
          <p className="rounded-lg border border-white/60 bg-white/40 px-3 py-1 text-xs text-[#1E2E4F]">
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
              <span className="rounded-full border border-[#31487A]/25 bg-white/50 px-2 py-0.5 text-[11px] font-semibold text-[#1E2E4F]">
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
    <div className="rounded-xl border border-white/80 bg-white/50 p-4 shadow-[inset_0_1px_0_rgba(255,255,255,0.8)]">
      <dt className="flex items-start justify-between gap-2 text-xs font-medium tracking-wide text-[#31487A] uppercase">
        {label}
        {badge}
      </dt>
      <dd>
        <div className="mt-2 flex flex-wrap items-end justify-between gap-x-3 gap-y-2">
          <p className="text-[1.75rem] leading-none font-bold whitespace-nowrap text-[#192338] tabular-nums">
            {value}
          </p>
          {graphic}
        </div>
        <p className="mt-2 text-xs text-[#31487A]">{caption}</p>
      </dd>
    </div>
  )
}

/**
 * Small decorative curve showing the DIRECTION against yesterday: rising teal when it went up, falling red when it
 * went down, flat grey when equal. Its shape is an icon, not real hour-by-hour data (the figures are in the tile).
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
  const style = {
    up: { stroke: '#0D9488', fill: '#14B8A6', end: '#0F766E' },
    down: { stroke: '#DC2626', fill: '#EF4444', end: '#B91C1C' },
    flat: { stroke: '#64748B', fill: '#64748B', end: '#475569' },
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
          <stop offset="0%" stopColor={style.fill} stopOpacity="0.35" />
          <stop offset="100%" stopColor={style.fill} stopOpacity="0" />
        </linearGradient>
      </defs>
      <path d={`${points} L96 40 L0 40 Z`} fill={`url(#${id})`} />
      <path
        d={points}
        stroke={style.stroke}
        strokeWidth="2"
        strokeLinecap="round"
        strokeLinejoin="round"
      />
      <circle cx="96" cy={endY} r="2.5" fill={style.end} />
    </svg>
  )
}

/** Small decorative bars for the live visitors tile (an icon, not data). */
function LiveBars() {
  const bars = [
    'h-3 bg-[#31487A]/35',
    'h-5 bg-[#31487A]/45',
    'h-4 bg-[#31487A]/55',
    'h-7 bg-[#31487A]/70',
    'h-6 bg-[#31487A]/80',
    'h-8 bg-[#1E2E4F]',
  ]
  return (
    <span aria-hidden className="flex h-9 shrink-0 items-end gap-1 pb-0.5">
      {bars.map((bar, index) => (
        <span key={index} className={cn('w-1.5 rounded-t', bar)} />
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

const barColors = [
  'from-[#31487A] to-[#1E2E4F]',
  'from-[#31487A]/90 to-[#31487A]',
  'from-[#8FB3E2] to-[#31487A]',
  'from-[#8FB3E2] to-[#5F86C0]',
  'from-[#D9E1F1] to-[#8FB3E2]',
]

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
                <span className="inline-flex shrink-0 items-center gap-1 rounded bg-[#D9E1F1] px-1.5 py-0.5 text-[10px] font-semibold text-[#1E2E4F]">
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
          <div className="h-3 overflow-hidden rounded-md bg-slate-100">
            <div
              className={cn(
                'h-full rounded-md bg-gradient-to-r',
                barColors[index] ?? barColors[barColors.length - 1]
              )}
              style={{ width: `${Math.max(6, (product.views / max) * 100)}%` }}
            />
          </div>
        </li>
      ))}
    </ol>
  )
}

const rankStyles = [
  'bg-primary text-primary-foreground',
  'bg-primary text-primary-foreground',
  'bg-primary text-primary-foreground',
]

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
                    rankStyles[index] ?? 'bg-slate-100 text-slate-600'
                  )}
                >
                  {index + 1}
                </span>
              </td>
              <td className="px-2 py-3">
                <div className="flex items-center gap-2.5">
                  <span
                    aria-hidden
                    className="flex size-8 shrink-0 items-center justify-center rounded-full bg-[#D9E1F1] text-xs font-semibold text-[#31487A]"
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
  return (
    <ol className="divide-y divide-slate-100">
      {products.map((product, index) => (
        <li
          key={product.productId ?? product.sku}
          className="flex items-center gap-3 py-3 text-sm"
        >
          <span className="flex size-6 shrink-0 items-center justify-center rounded-md bg-[#D9E1F1] text-xs font-bold text-[#31487A]">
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

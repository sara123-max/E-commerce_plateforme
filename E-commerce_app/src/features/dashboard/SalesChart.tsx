import { useId, useState } from 'react'
import { formatPrice } from '@/lib/money'
import type { SalesGranularity, SalesPoint } from './dashboard-api'
import { granularityName } from './dashboard-period'

const WIDTH = 800
const HEIGHT = 260
const PAD = { top: 16, right: 16, bottom: 32, left: 64 }

const compact = new Intl.NumberFormat('fr-FR', {
  notation: 'compact',
  maximumFractionDigits: 1,
})
const dayLabel = new Intl.DateTimeFormat('fr-FR', {
  day: 'numeric',
  month: 'short',
  timeZone: 'UTC',
})
const monthLabel = new Intl.DateTimeFormat('fr-FR', {
  month: 'short',
  year: 'numeric',
  timeZone: 'UTC',
})

/** A week is shown by its Monday: "14 déc." on the axis, "Semaine du 14 déc." elsewhere. */
function pointLabel(
  period: string,
  granularity: SalesGranularity,
  long = false
) {
  const [year, month, day] = period.split('-').map(Number)
  const date = new Date(Date.UTC(year, month - 1, day))
  if (granularity === 'Month') return monthLabel.format(date)
  const label = dayLabel.format(date)
  return granularity === 'Week' && long ? `Semaine du ${label}` : label
}

/** A round top value for the axis: 1, 2, 2.5 or 5 × a power of ten. */
function niceMax(value: number) {
  if (value <= 0) return 1
  const power = 10 ** Math.floor(Math.log10(value))
  const step = [1, 2, 2.5, 5, 10].find((s) => s * power >= value) ?? 10
  return step * power
}

/**
 * Revenue per day or month (delivered orders, D36), drawn as an area chart in plain SVG (no chart library).
 * A hidden table gives the same figures to screen readers.
 */
export function SalesChart({
  points,
  granularity,
}: {
  points: SalesPoint[]
  granularity: SalesGranularity
}) {
  const gradientId = useId()
  const [hover, setHover] = useState<number | null>(null)
  const max = niceMax(Math.max(0, ...points.map((p) => p.revenue)))
  const innerWidth = WIDTH - PAD.left - PAD.right
  const innerHeight = HEIGHT - PAD.top - PAD.bottom
  const x = (index: number) =>
    PAD.left +
    (points.length <= 1
      ? innerWidth / 2
      : (index / (points.length - 1)) * innerWidth)
  const y = (value: number) =>
    PAD.top + innerHeight - (value / max) * innerHeight

  const line = points
    .map(
      (p, i) =>
        `${i === 0 ? 'M' : 'L'}${x(i).toFixed(1)},${y(p.revenue).toFixed(1)}`
    )
    .join(' ')
  const area =
    points.length > 0
      ? `${line} L${x(points.length - 1).toFixed(1)},${y(0)} L${x(0).toFixed(1)},${y(0)} Z`
      : ''
  const ticks = [0, 0.25, 0.5, 0.75, 1].map((ratio) => ratio * max)
  const labelEvery = Math.max(1, Math.ceil(points.length / 7))
  const hovered = hover === null ? null : points[hover]

  function onMove(event: React.MouseEvent<SVGRectElement>) {
    if (points.length === 0) return
    const box = event.currentTarget.getBoundingClientRect()
    const ratio = (event.clientX - box.left) / box.width
    const index = Math.round(ratio * (points.length - 1))
    setHover(Math.min(points.length - 1, Math.max(0, index)))
  }

  return (
    <div className="relative">
      <svg
        viewBox={`0 0 ${WIDTH} ${HEIGHT}`}
        className="h-auto w-full"
        role="img"
        aria-label="Chiffre d'affaires sur la période"
      >
        <defs>
          <linearGradient id={gradientId} x1="0" y1="0" x2="0" y2="1">
            <stop
              offset="0%"
              style={{ stopColor: 'var(--dash-line)', stopOpacity: 0.28 }}
            />
            <stop
              offset="100%"
              style={{ stopColor: 'var(--dash-line)', stopOpacity: 0 }}
            />
          </linearGradient>
        </defs>
        {ticks.map((tick) => (
          <g key={tick}>
            <line
              x1={PAD.left}
              x2={WIDTH - PAD.right}
              y1={y(tick)}
              y2={y(tick)}
              stroke="#E8ECF3"
            />
            <text
              x={PAD.left - 10}
              y={y(tick) + 4}
              textAnchor="end"
              className="fill-slate-400 text-[11px]"
            >
              {compact.format(tick)} DT
            </text>
          </g>
        ))}
        {points.map((p, i) =>
          i % labelEvery === 0 || i === points.length - 1 ? (
            <text
              key={p.period}
              x={x(i)}
              y={HEIGHT - 10}
              textAnchor="middle"
              className="fill-slate-400 text-[11px]"
            >
              {pointLabel(p.period, granularity)}
            </text>
          ) : null
        )}
        {area ? <path d={area} fill={`url(#${gradientId})`} /> : null}
        {line ? (
          <path
            d={line}
            fill="none"
            style={{ stroke: 'var(--dash-line)' }}
            strokeWidth={2.5}
            strokeLinejoin="round"
            strokeLinecap="round"
          />
        ) : null}
        {hovered && hover !== null ? (
          <g>
            <line
              x1={x(hover)}
              x2={x(hover)}
              y1={PAD.top}
              y2={PAD.top + innerHeight}
              style={{ stroke: 'var(--dash-line-soft)' }}
              strokeDasharray="4 4"
            />
            <circle
              cx={x(hover)}
              cy={y(hovered.revenue)}
              r={5}
              fill="white"
              style={{ stroke: 'var(--dash-line)' }}
              strokeWidth={2.5}
            />
          </g>
        ) : null}
        <rect
          x={PAD.left}
          y={PAD.top}
          width={innerWidth}
          height={innerHeight}
          fill="transparent"
          onMouseMove={onMove}
          onMouseLeave={() => setHover(null)}
        />
      </svg>

      {hovered && hover !== null ? (
        <div
          className="pointer-events-none absolute top-2 z-10 -translate-x-1/2 rounded-lg bg-[#192338] px-3 py-2 text-xs whitespace-nowrap text-[#D9E1F1] shadow-lg"
          style={{ left: `${(x(hover) / WIDTH) * 100}%` }}
          aria-hidden
        >
          <p className="font-semibold text-white">
            {pointLabel(hovered.period, granularity, true)}
          </p>
          <p>Chiffre d'affaires : {formatPrice(hovered.revenue)}</p>
          <p>
            Commandes passées : {hovered.orders} · livrées :{' '}
            {hovered.deliveredOrders}
          </p>
        </div>
      ) : null}

      <table className="sr-only">
        <caption>Ventes par {granularityName(granularity)}</caption>
        <thead>
          <tr>
            <th scope="col">
              {granularity === 'Month'
                ? 'Mois'
                : granularity === 'Week'
                  ? 'Semaine'
                  : 'Jour'}
            </th>
            <th scope="col">Chiffre d'affaires</th>
            <th scope="col">Commandes passées</th>
          </tr>
        </thead>
        <tbody>
          {points.map((p) => (
            <tr key={p.period}>
              <td>{pointLabel(p.period, granularity, true)}</td>
              <td>{formatPrice(p.revenue)}</td>
              <td>{p.orders}</td>
            </tr>
          ))}
        </tbody>
      </table>
    </div>
  )
}

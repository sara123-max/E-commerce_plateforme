import type { SalesGranularity } from './dashboard-api'

/** Period choices of the dashboard filter bar. */
export type PeriodPreset = 'today' | '7d' | '30d' | 'month' | 'custom'

export const periodPresetLabels: Record<PeriodPreset, string> = {
  today: "Aujourd'hui",
  '7d': '7 derniers jours',
  '30d': '30 derniers jours',
  month: 'Ce mois-ci',
  custom: 'Personnalisé',
}

/** A local calendar day as "2026-12-19" (the browser's day, as the shop's dashboard is used in Tunisia). */
export function toDay(date: Date): string {
  const month = String(date.getMonth() + 1).padStart(2, '0')
  const day = String(date.getDate()).padStart(2, '0')
  return `${date.getFullYear()}-${month}-${day}`
}

function addDays(date: Date, days: number) {
  const copy = new Date(date)
  copy.setDate(copy.getDate() + days)
  return copy
}

/** The from / to days of a preset (both included). */
export function presetRange(
  preset: Exclude<PeriodPreset, 'custom'>,
  now = new Date()
): { from: string; to: string } {
  const to = toDay(now)
  switch (preset) {
    case 'today':
      return { from: to, to }
    case '7d':
      return { from: toDay(addDays(now, -6)), to }
    case '30d':
      return { from: toDay(addDays(now, -29)), to }
    case 'month':
      return { from: toDay(new Date(now.getFullYear(), now.getMonth(), 1)), to }
  }
}

/** The two scales of the delivered-orders chart, with their own range (independent of the period filter). */
export type ChartScale = 'Week' | 'Month'

export const chartScaleLabels: Record<ChartScale, string> = {
  Week: 'Par semaine',
  Month: 'Par mois',
}

/**
 * Range of the chart: the last 12 weeks (from a Monday) or the last 12 months (from the 1st), today included.
 */
export function chartRange(
  scale: ChartScale,
  now = new Date()
): { from: string; to: string } {
  const to = toDay(now)
  if (scale === 'Month') {
    return {
      from: toDay(new Date(now.getFullYear(), now.getMonth() - 11, 1)),
      to,
    }
  }
  const monday = addDays(now, -((now.getDay() + 6) % 7))
  return { from: toDay(addDays(monday, -7 * 11)), to }
}

/** Number of days of a period, both ends included. */
export function periodLength(from: string, to: string) {
  const start = Date.UTC(...dayParts(from))
  const end = Date.UTC(...dayParts(to))
  return Math.round((end - start) / 86_400_000) + 1
}

function dayParts(day: string): [number, number, number] {
  const [year, month, date] = day.split('-').map(Number)
  return [year, month - 1, date]
}

/** Up to two weeks the chart shows days, up to about three months weeks (Monday to Sunday), beyond months. */
export function granularityFor(from: string, to: string): SalesGranularity {
  const days = periodLength(from, to)
  if (days <= 14) return 'Day'
  return days <= 92 ? 'Week' : 'Month'
}

/** "jour", "semaine" or "mois", for titles. */
export function granularityName(granularity: SalesGranularity) {
  if (granularity === 'Month') return 'mois'
  return granularity === 'Week' ? 'semaine' : 'jour'
}

const longDay = new Intl.DateTimeFormat('fr-FR', {
  day: 'numeric',
  month: 'short',
  year: 'numeric',
  timeZone: 'UTC',
})

/** "19 déc. 2026" for a day string. */
export function formatDayLong(day: string) {
  return longDay.format(new Date(Date.UTC(...dayParts(day))))
}

/** "20 nov. 2026 – 19 déc. 2026", or one day. */
export function formatPeriod(from: string, to: string) {
  return from === to
    ? formatDayLong(from)
    : `${formatDayLong(from)} – ${formatDayLong(to)}`
}

/** % change between two numbers (one decimal), null without a base. */
export function percentChange(current: number, previous: number) {
  return previous === 0
    ? null
    : Math.round(((current - previous) / previous) * 1000) / 10
}

/** "+14,2 %", "−3 %", "0 %". */
export function formatChange(change: number) {
  const sign = change > 0 ? '+' : change < 0 ? '−' : ''
  return `${sign}${Math.abs(change).toLocaleString('fr-FR', { maximumFractionDigits: 1 })} %`
}

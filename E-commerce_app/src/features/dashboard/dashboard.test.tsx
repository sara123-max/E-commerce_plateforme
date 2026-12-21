import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { routes } from '@/app/router'
import { renderRoutes } from '@/test/render'
import { callsTo, fakeApi, jsonResponse } from '@/test/fake-api'
import { merchantSession } from '@/test/auth-fixtures'
import {
  resetSessionForTests,
  startSession,
} from '@/features/auth/session/session'
import type {
  DashboardKpis,
  DashboardToday,
  LoyalCustomer,
  MostViewedProducts,
  SalesChart,
  TopProduct,
} from './dashboard-api'

function signIn(permissions = ['dashboard.view']) {
  const session = merchantSession()
  startSession({ ...session, store: { ...session.store!, permissions } })
}

const today: DashboardToday = {
  day: '2026-12-19',
  measuredAt: '2026-12-19T14:30:00Z',
  visitorsNow: 7,
  liveWindowMinutes: 5,
  visits: 120,
  visitsYesterday: 100,
  orders: 4,
  ordersYesterday: 0,
  orderedAmount: 214,
  orderedAmountYesterday: 0,
}

const kpis: DashboardKpis = {
  from: '2026-11-20',
  to: '2026-12-19',
  revenue: 1500,
  orders: 30,
  productsSold: 45,
  newCustomers: 6,
  visits: 900,
  customers: 40,
  previous: {
    from: '2026-10-21',
    to: '2026-11-19',
    revenue: 1000,
    orders: 30,
    productsSold: 50,
    newCustomers: 0,
    visits: 600,
  },
  changes: {
    revenue: 50,
    orders: 0,
    productsSold: -10,
    newCustomers: null,
    visits: 50,
  },
}

const viewed: MostViewedProducts = {
  from: '2026-11-20',
  to: '2026-12-19',
  totalViews: 60,
  products: [
    {
      productId: 3,
      name: 'Fouta tissée main',
      sku: 'FT-01',
      price: 48,
      promoPrice: null,
      status: 'Active',
      views: 40,
    },
    {
      productId: 4,
      name: 'Carafe en céramique',
      sku: 'CR-01',
      price: 85,
      promoPrice: 70,
      status: 'Active',
      views: 20,
    },
  ],
}

const loyal: LoyalCustomer[] = [
  {
    customerId: 9,
    fullName: 'Amira Ben Salem',
    email: 'amira@mail.tn',
    phone: null,
    city: 'Tunis',
    deliveredOrders: 24,
    totalSpent: 4820,
    lastOrderAt: '2026-12-17T10:00:00Z',
  },
]

const sales: SalesChart = {
  from: '2026-11-20',
  to: '2026-12-19',
  granularity: 'Day',
  points: [
    {
      period: '2026-12-18',
      revenue: 100,
      deliveredOrders: 1,
      productsSold: 2,
      orders: 3,
    },
    {
      period: '2026-12-19',
      revenue: 250,
      deliveredOrders: 2,
      productsSold: 3,
      orders: 1,
    },
  ],
}

const top: TopProduct[] = [
  {
    productId: null,
    name: 'Ancienne chemise',
    sku: 'OLD-1',
    quantitySold: 12,
    revenue: 600,
    stillInCatalogue: false,
  },
]

function api() {
  return fakeApi({
    'GET /dashboard/today': () => jsonResponse(today),
    'GET /dashboard/kpis': () => jsonResponse(kpis),
    'GET /dashboard/sales': () => jsonResponse(sales),
    'GET /dashboard/most-viewed-products': () => jsonResponse(viewed),
    'GET /dashboard/loyal-customers': () => jsonResponse(loyal),
    'GET /dashboard/top-products': () => jsonResponse(top),
  })
}

/** The URL of the last sales chart request. */
function lastSalesUrl(fetchMock: ReturnType<typeof fakeApi>) {
  const last = callsTo(fetchMock, 'GET /dashboard/sales').at(-1)
  return last ? new URL(String(last[0])) : undefined
}

beforeEach(() => resetSessionForTests({ status: 'anonymous' }))
afterEach(() => {
  vi.unstubAllGlobals()
  resetSessionForTests()
})

describe('merchant dashboard', () => {
  it('shows today in real time against yesterday', async () => {
    signIn()
    api()
    renderRoutes(routes, '/dashboard')

    const live = await screen.findByRole('region', { name: "Aujourd'hui" })
    expect(await within(live).findByText('7')).toBeInTheDocument()
    expect(within(live).getByText("Visites aujourd'hui")).toBeInTheDocument()
    expect(within(live).getByText('+20 %')).toBeInTheDocument()
    expect(
      within(live).getByText('Contre 100 hier à la même heure')
    ).toBeInTheDocument()
    // Orders and the ordered amount are compared with the whole of yesterday.
    expect(
      within(live).getByText('Contre 0 hier (toute la journée)')
    ).toBeInTheDocument()
    // No orders yesterday: no percentage.
    expect(within(live).getAllByText('—').length).toBeGreaterThanOrEqual(2)
    // Every figure went up: three rising curves.
    expect(live.querySelectorAll('[data-trend="up"]')).toHaveLength(3)
  })

  it('switches the delivered-orders chart between weeks and months', async () => {
    signIn()
    const fetchMock = api()
    const user = userEvent.setup()
    renderRoutes(routes, '/dashboard')

    const chart = await screen.findByRole('region', {
      name: "Chiffre d'affaires",
    })
    const scale = within(chart).getByRole('radiogroup', {
      name: 'Échelle du graphique',
    })
    expect(
      within(scale).getByRole('radio', { name: 'Par semaine' })
    ).toHaveAttribute('aria-checked', 'true')
    await waitFor(() =>
      expect(lastSalesUrl(fetchMock)?.searchParams.get('granularity')).toBe(
        'Week'
      )
    )

    await user.click(within(scale).getByRole('radio', { name: 'Par mois' }))

    expect(
      within(chart).getByText(
        'Commandes livrées par mois, sur les 12 derniers mois'
      )
    ).toBeInTheDocument()
    await waitFor(() =>
      expect(lastSalesUrl(fetchMock)?.searchParams.get('granularity')).toBe(
        'Month'
      )
    )
    expect(lastSalesUrl(fetchMock)?.searchParams.get('from')).toMatch(/-01$/)
  })

  it('draws a falling red curve when a figure went down', async () => {
    signIn()
    fakeApi({
      'GET /dashboard/today': () =>
        jsonResponse({ ...today, visits: 80, visitsYesterday: 100 }),
      'GET /dashboard/kpis': () => jsonResponse(kpis),
      'GET /dashboard/sales': () => jsonResponse(sales),
      'GET /dashboard/most-viewed-products': () => jsonResponse(viewed),
      'GET /dashboard/loyal-customers': () => jsonResponse(loyal),
      'GET /dashboard/top-products': () => jsonResponse(top),
    })
    renderRoutes(routes, '/dashboard')

    const live = await screen.findByRole('region', { name: "Aujourd'hui" })
    expect(await within(live).findByText('−20 %')).toBeInTheDocument()
    expect(live.querySelectorAll('[data-trend="down"]')).toHaveLength(1)
  })

  it('shows the period figures with the previous period, and hides the comparison on request', async () => {
    signIn()
    api()
    const user = userEvent.setup()
    renderRoutes(routes, '/dashboard')

    expect(await screen.findByText(/1.500,000 DT/)).toBeInTheDocument()
    expect(screen.getByText('−10 %')).toBeInTheDocument()
    expect(
      screen.getByText(/Période précédente : 1.000,000 DT/)
    ).toBeInTheDocument()

    await user.click(
      screen.getByRole('checkbox', { name: 'Comparer à la période précédente' })
    )
    expect(screen.queryByText(/Période précédente :/)).not.toBeInTheDocument()
    expect(screen.getByText('40 clients au total')).toBeInTheDocument()
  })

  it('lists the most viewed products and the most loyal customers with links', async () => {
    signIn()
    api()
    renderRoutes(routes, '/dashboard')

    const viewedPanel = await screen.findByRole('region', {
      name: 'Produits les plus vus',
    })
    expect(
      await within(viewedPanel).findByRole('link', {
        name: 'Fouta tissée main',
      })
    ).toHaveAttribute('href', '/dashboard/products/3')
    expect(within(viewedPanel).getByText('Le plus vu')).toBeInTheDocument()
    expect(within(viewedPanel).getByText('60 vues')).toBeInTheDocument()

    const loyalPanel = screen.getByRole('region', {
      name: 'Clients les plus fidèles',
    })
    expect(
      await within(loyalPanel).findByRole('link', { name: 'Amira Ben Salem' })
    ).toHaveAttribute('href', '/dashboard/customers/9')
    expect(within(loyalPanel).getByText('Tunis')).toBeInTheDocument()

    const best = screen.getByRole('region', { name: 'Meilleures ventes' })
    expect(await within(best).findByText('(supprimé)')).toBeInTheDocument()
  })

  it('asks the API for the chosen period', async () => {
    signIn()
    const fetchMock = api()
    const user = userEvent.setup()
    renderRoutes(routes, '/dashboard')
    await screen.findByText(/1.500,000 DT/)

    await user.click(screen.getByRole('radio', { name: "Aujourd'hui" }))

    const last = callsTo(fetchMock, 'GET /dashboard/kpis').at(-1)!
    const url = new URL(String(last[0]))
    expect(url.searchParams.get('from')).toBe(url.searchParams.get('to'))
  })

  it('shows a simple welcome to a member without the dashboard permission', async () => {
    signIn(['orders.read'])
    const fetchMock = fakeApi({})
    renderRoutes(routes, '/dashboard')

    expect(
      await screen.findByRole('heading', { name: 'Bonjour Amina Ben Ali' })
    ).toBeInTheDocument()
    expect(
      screen.getByText(/Bienvenue dans le tableau de bord/)
    ).toBeInTheDocument()
    expect(callsTo(fetchMock, 'GET /dashboard/kpis')).toHaveLength(0)
  })
})

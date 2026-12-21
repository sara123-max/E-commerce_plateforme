import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { screen, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { routes } from '@/app/router'
import { renderRoutes } from '@/test/render'
import {
  callsTo,
  fakeApi,
  jsonResponse,
  problemResponse,
} from '@/test/fake-api'
import { merchantSession } from '@/test/auth-fixtures'
import {
  resetSessionForTests,
  startSession,
} from '@/features/auth/session/session'
import type {
  CurrentSubscription,
  Plan,
  Subscription,
} from './subscription-api'

const OWNER = ['subscription.read', 'subscription.manage']

function signIn(permissions = OWNER) {
  const session = merchantSession()
  startSession({ ...session, store: { ...session.store!, permissions } })
}

const inDays = (days: number) =>
  new Date(Date.now() + days * 86_400_000).toISOString()

const starter: Plan = {
  id: 1,
  name: 'Starter',
  monthlyPrice: 110,
  yearlyPrice: 1100,
  maxProducts: 100,
  maxUsers: 2,
  isActive: true,
  sortOrder: 1,
}
const business: Plan = {
  id: 2,
  name: 'Business',
  monthlyPrice: 300,
  yearlyPrice: 3000,
  maxProducts: 1000,
  maxUsers: 10,
  isActive: true,
  sortOrder: 2,
}

const row: Subscription = {
  id: 10,
  isTrial: true,
  planId: null,
  planName: null,
  billingPeriod: null,
  status: 'Trial',
  trialEndsAt: inDays(10),
  startsAt: inDays(-4),
  endsAt: null,
  price: null,
  maxProducts: 100,
  maxUsers: 2,
  requestedAt: null,
  amountPaid: null,
  confirmedAt: null,
  cancellationRequestedAt: null,
  endedAt: null,
}

function state(
  overrides: Partial<CurrentSubscription> = {}
): CurrentSubscription {
  return {
    current: row,
    next: null,
    pending: null,
    access: 'Full',
    usage: { products: 12, maxProducts: 100, users: 1, maxUsers: 2 },
    canRequest: true,
    canRenew: false,
    canCancel: false,
    ...overrides,
  }
}

function api(current: CurrentSubscription, extra = {}) {
  return fakeApi({
    'GET /subscriptions/current': () => jsonResponse(current),
    'GET /subscriptions/history': () => jsonResponse([current.current ?? row]),
    'GET /plans': () => jsonResponse([starter, business]),
    ...extra,
  })
}

beforeEach(() => resetSessionForTests({ status: 'anonymous' }))
afterEach(() => {
  vi.unstubAllGlobals()
  resetSessionForTests()
})

describe('subscription page', () => {
  it('shows the trial, the limits used and the plans', async () => {
    signIn()
    api(state())
    renderRoutes(routes, '/dashboard/subscription')

    expect(
      await screen.findByRole('heading', { name: 'Essai gratuit' })
    ).toBeInTheDocument()
    expect(screen.getByText(/10 jours restants/)).toBeInTheDocument()
    expect(
      screen.getByRole('progressbar', { name: 'Produits utilisés' })
    ).toHaveAttribute('aria-valuenow', '12')
    expect(
      await screen.findByRole('heading', { name: 'Business' })
    ).toBeInTheDocument()
    expect(screen.getByText(/Jusqu'à 1.000 produits/)).toBeInTheDocument()
  })

  it('sends a request for the chosen plan and period, then shows the payment to make', async () => {
    signIn()
    const pending: Subscription = {
      ...row,
      id: 11,
      isTrial: false,
      planId: 2,
      planName: 'Business',
      billingPeriod: 'Yearly',
      status: 'Pending',
      trialEndsAt: null,
      startsAt: null,
      price: 3000,
      requestedAt: new Date().toISOString(),
    }
    let current = state()
    const fetchMock = fakeApi({
      'GET /subscriptions/current': () => jsonResponse(current),
      'GET /subscriptions/history': () => jsonResponse([row]),
      'GET /plans': () => jsonResponse([starter, business]),
      'POST /subscriptions': () => {
        current = state({ pending, canRequest: false })
        return jsonResponse(current)
      },
    })
    const user = userEvent.setup()
    renderRoutes(routes, '/dashboard/subscription')

    await user.click(await screen.findByRole('radio', { name: 'Annuel' }))
    expect(screen.getByText(/3.000,000 DT/)).toBeInTheDocument()
    await user.click(
      screen.getByRole('button', { name: 'Choisir la formule Business' })
    )
    const dialog = await screen.findByRole('dialog')
    expect(within(dialog).getByText(/Annuel/)).toBeInTheDocument()
    await user.click(
      within(dialog).getByRole('button', { name: 'Envoyer la demande' })
    )

    expect(
      await screen.findByRole('heading', { name: 'Demande en attente' })
    ).toBeInTheDocument()
    expect(callsTo(fetchMock, 'POST /subscriptions')[0][1]?.body).toBe(
      JSON.stringify({ planId: 2, billingPeriod: 'Yearly' })
    )
    expect(
      screen.getByRole('button', { name: 'Choisir la formule Starter' })
    ).toBeDisabled()
  })

  it('cancels a paid period after a warning', async () => {
    signIn()
    const paid: Subscription = {
      ...row,
      isTrial: false,
      planId: 1,
      planName: 'Starter',
      billingPeriod: 'Monthly',
      status: 'Active',
      trialEndsAt: null,
      endsAt: inDays(20),
      price: 110,
    }
    let current = state({ current: paid, canCancel: true, canRenew: true })
    const fetchMock = fakeApi({
      'GET /subscriptions/current': () => jsonResponse(current),
      'GET /subscriptions/history': () => jsonResponse([paid]),
      'GET /plans': () => jsonResponse([starter, business]),
      'POST /subscriptions/cancel': () => {
        current = state({
          current: {
            ...paid,
            cancellationRequestedAt: new Date().toISOString(),
          },
          canRequest: false,
        })
        return jsonResponse(current)
      },
    })
    const user = userEvent.setup()
    renderRoutes(routes, '/dashboard/subscription')

    await user.click(await screen.findByRole('button', { name: 'Résilier' }))
    const dialog = await screen.findByRole('dialog')
    expect(
      within(dialog).getByText(/Cette action est définitive/)
    ).toBeInTheDocument()
    await user.click(within(dialog).getByRole('button', { name: 'Résilier' }))

    expect(
      await screen.findByText(/Vous avez résilié votre abonnement/)
    ).toBeInTheDocument()
    expect(callsTo(fetchMock, 'POST /subscriptions/cancel')).toHaveLength(1)
  })

  it('lets every role read but only the owner act', async () => {
    signIn(['subscription.read'])
    api(state())
    renderRoutes(routes, '/dashboard/subscription')

    expect(
      await screen.findByText(
        'Seul le propriétaire de la boutique peut changer de formule.'
      )
    ).toBeInTheDocument()
    expect(
      await screen.findByRole('button', { name: 'Choisir la formule Business' })
    ).toBeDisabled()
  })
})

describe('shop access banner', () => {
  it('says the dashboard is read-only when nothing runs any more', async () => {
    signIn()
    api(state({ current: null, access: 'ReadOnly' }))
    renderRoutes(routes, '/dashboard/subscription')

    expect(await screen.findByRole('alert')).toHaveTextContent(
      /le tableau de bord est en lecture seule/
    )
    expect(
      screen.getByRole('heading', { name: 'Aucune formule active' })
    ).toBeInTheDocument()
  })

  it('explains a suspension with the message of the API', async () => {
    signIn()
    fakeApi({
      'GET /subscriptions/current': () =>
        problemResponse(403, {
          title: 'Boutique suspendue.',
          detail: 'Votre boutique a été suspendue par l’équipe TuniShop.',
          code: 'store_suspended',
        }),
    })
    renderRoutes(routes, '/dashboard')

    const alert = await screen.findByRole('alert')
    expect(alert).toHaveTextContent('Boutique suspendue.')
    expect(alert).toHaveTextContent(
      'Votre boutique a été suspendue par l’équipe TuniShop.'
    )
  })

  it('warns when the trial ends in the next days', async () => {
    signIn()
    api(state({ current: { ...row, trialEndsAt: inDays(2) } }))
    renderRoutes(routes, '/dashboard')

    expect(
      await screen.findByText('Votre essai gratuit se termine dans 2 jours.')
    ).toBeInTheDocument()
  })
})

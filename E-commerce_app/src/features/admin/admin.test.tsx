import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { screen, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { routes } from '@/app/router'
import { renderRoutes } from '@/test/render'
import { callsTo, fakeApi, jsonResponse } from '@/test/fake-api'
import { superAdminSession } from '@/test/auth-fixtures'
import {
  resetSessionForTests,
  startSession,
} from '@/features/auth/session/session'
import type { PagedResult } from '@/types/api'
import type {
  AdminPlan,
  AdminStore,
  AdminStoreDetails,
  AdminSubscription,
  Monitoring,
  SystemLog,
} from './admin-api'

function paged<T>(items: T[]): PagedResult<T> {
  return {
    items,
    page: 1,
    pageSize: 20,
    total: items.length,
    totalPages: items.length ? 1 : 0,
  }
}

const fashion: AdminStore = {
  id: 7,
  name: 'Fashion Store',
  subdomain: 'fashion',
  status: 'Active',
  created: '2026-12-01T10:00:00Z',
  subscriptionState: 'Trial',
  planId: null,
  planName: null,
  subscriptionEndsAt: '2026-12-15T10:00:00Z',
  hasPendingRequest: true,
}

const pending: AdminSubscription = {
  id: 31,
  storeId: 7,
  storeName: 'Fashion Store',
  storeSubdomain: 'fashion',
  isTrial: false,
  planId: 2,
  planName: 'Business',
  billingPeriod: 'Monthly',
  status: 'Pending',
  trialEndsAt: null,
  startsAt: null,
  endsAt: null,
  price: 300,
  amountPaid: null,
  requestedAt: '2026-12-10T09:00:00Z',
  confirmedAt: null,
  cancellationRequestedAt: null,
  endedAt: null,
}

const details: AdminStoreDetails = {
  id: 7,
  name: 'Fashion Store',
  subdomain: 'fashion',
  status: 'Active',
  created: '2026-12-01T10:00:00Z',
  contactEmail: 'contact@fashion.tn',
  contactPhone: null,
  owner: {
    userId: 'u1',
    fullName: 'Amina Ben Ali',
    email: 'amina@mail.tn',
    phone: null,
  },
  subscriptionState: 'Trial',
  current: null,
  next: null,
  pending: null,
  history: [],
  usage: {
    products: 12,
    maxProducts: 100,
    users: 1,
    maxUsers: 2,
    orders: 4,
    customers: 3,
  },
  suspension: null,
}

beforeEach(() => {
  resetSessionForTests({ status: 'anonymous' })
  startSession(superAdminSession())
})
afterEach(() => {
  vi.unstubAllGlobals()
  resetSessionForTests()
})

describe('super admin area', () => {
  it('lists the shops and filters them', async () => {
    const fetchMock = fakeApi({
      'GET /admin/stores': () => jsonResponse(paged([fashion])),
    })
    const user = userEvent.setup()
    renderRoutes(routes, '/admin')

    const row = (await screen.findAllByRole('row'))[1]
    expect(
      within(row).getByRole('link', { name: 'Fashion Store' })
    ).toHaveAttribute('href', '/admin/stores/7')
    expect(within(row).getByText('Essai')).toBeInTheDocument()
    expect(within(row).getByText('Paiement en attente')).toBeInTheDocument()

    await user.selectOptions(
      screen.getByRole('combobox', { name: 'Statut de la boutique' }),
      'Suspendues'
    )
    const last = callsTo(fetchMock, 'GET /admin/stores').at(-1)!
    expect(new URL(String(last[0])).searchParams.get('status')).toBe(
      'Suspended'
    )
  })

  it('suspends a shop with a reason', async () => {
    const fetchMock = fakeApi({
      'GET /admin/stores/7': () => jsonResponse(details),
      'POST /admin/stores/7/suspend': () =>
        jsonResponse({
          ...details,
          status: 'Suspended',
          suspension: {
            suspendedAt: '2026-12-19T10:00:00Z',
            suspendedBy: 'Admin',
            reason: 'Contenu non conforme',
          },
        }),
    })
    const user = userEvent.setup()
    renderRoutes(routes, '/admin/stores/7')

    await user.click(await screen.findByRole('button', { name: 'Suspendre' }))
    const dialog = await screen.findByRole('dialog')
    await user.click(within(dialog).getByRole('button', { name: 'Suspendre' }))
    expect(
      await within(dialog).findByText('Indiquez le motif de la suspension.')
    ).toBeInTheDocument()

    await user.type(
      within(dialog).getByLabelText('Motif'),
      'Contenu non conforme'
    )
    await user.click(within(dialog).getByRole('button', { name: 'Suspendre' }))

    await vi.waitFor(() =>
      expect(callsTo(fetchMock, 'POST /admin/stores/7/suspend')).toHaveLength(1)
    )
    expect(callsTo(fetchMock, 'POST /admin/stores/7/suspend')[0][1]?.body).toBe(
      JSON.stringify({ reason: 'Contenu non conforme' })
    )
  })

  it('enters a shop with the support access, then comes back to the admin area', async () => {
    fakeApi({
      'GET /admin/stores/7': () => jsonResponse(details),
      'POST /admin/stores/7/access': () =>
        jsonResponse({
          accessToken: 'support-token',
          accessTokenExpiresAt: '2030-01-01T00:00:00Z',
          store: {
            id: 7,
            name: 'Fashion Store',
            subdomain: 'fashion',
            role: null,
            permissions: [],
            isPlatformAccess: true,
          },
        }),
      'POST /auth/refresh': () => jsonResponse(superAdminSession()),
      'GET /admin/stores': () => jsonResponse(paged([fashion])),
    })
    const user = userEvent.setup()
    renderRoutes(routes, '/admin/stores/7')

    await user.click(
      await screen.findByRole('button', { name: 'Entrer dans la boutique' })
    )
    expect(
      await screen.findByText(
        /Accès support : vous agissez dans cette boutique/
      )
    ).toBeInTheDocument()

    await user.click(
      screen.getByRole('button', { name: "Quitter l'accès support" })
    )
    expect(
      await screen.findByRole('heading', { name: 'Boutiques' })
    ).toBeInTheDocument()
  })

  it('confirms an offline payment with the amount received and a note', async () => {
    const fetchMock = fakeApi({
      'GET /admin/subscriptions/pending': () => jsonResponse(paged([pending])),
      'POST /admin/subscriptions/31/confirm-payment': () =>
        jsonResponse({ subscription: { ...pending, status: 'Active' } }),
    })
    const user = userEvent.setup()
    renderRoutes(routes, '/admin/payments')

    await user.click(
      await screen.findByRole('button', {
        name: 'Confirmer le paiement de Fashion Store',
      })
    )
    const dialog = await screen.findByRole('dialog')
    expect(within(dialog).getByLabelText('Montant reçu (DT)')).toHaveValue(
      '300,000'
    )
    await user.type(
      within(dialog).getByLabelText('Note interne (facultatif)'),
      'Virement BIAT 4521'
    )
    await user.click(
      within(dialog).getByRole('button', { name: 'Confirmer le paiement' })
    )

    await vi.waitFor(() =>
      expect(
        callsTo(fetchMock, 'POST /admin/subscriptions/31/confirm-payment')
      ).toHaveLength(1)
    )
    expect(
      callsTo(fetchMock, 'POST /admin/subscriptions/31/confirm-payment')[0][1]
        ?.body
    ).toBe(JSON.stringify({ amountPaid: 300, note: 'Virement BIAT 4521' }))
  })

  it('creates a plan with an unlimited limit', async () => {
    const created: AdminPlan = {
      plan: {
        id: 3,
        name: 'Enterprise',
        monthlyPrice: 400,
        yearlyPrice: 4000,
        maxProducts: null,
        maxUsers: 20,
        isActive: true,
        sortOrder: 3,
      },
      activeSubscriptions: 0,
      pendingRequests: 0,
      created: '2026-12-19T10:00:00Z',
      lastModified: '2026-12-19T10:00:00Z',
    }
    const fetchMock = fakeApi({
      'GET /admin/plans': () => jsonResponse([]),
      'POST /admin/plans': () => jsonResponse(created, 201),
    })
    const user = userEvent.setup()
    renderRoutes(routes, '/admin/plans')

    await user.click(
      await screen.findByRole('button', { name: 'Nouvelle formule' })
    )
    const dialog = await screen.findByRole('dialog')
    await user.type(within(dialog).getByLabelText('Nom'), 'Enterprise')
    await user.type(within(dialog).getByLabelText('Prix mensuel (DT)'), '400')
    await user.type(within(dialog).getByLabelText('Prix annuel (DT)'), '4000')
    await user.type(within(dialog).getByLabelText('Utilisateurs maximum'), '20')
    await user.clear(within(dialog).getByLabelText("Ordre d'affichage"))
    await user.type(within(dialog).getByLabelText("Ordre d'affichage"), '3')
    await user.click(
      within(dialog).getByRole('button', { name: 'Enregistrer' })
    )

    await vi.waitFor(() =>
      expect(callsTo(fetchMock, 'POST /admin/plans')).toHaveLength(1)
    )
    expect(
      JSON.parse(String(callsTo(fetchMock, 'POST /admin/plans')[0][1]?.body))
    ).toEqual({
      name: 'Enterprise',
      monthlyPrice: 400,
      yearlyPrice: 4000,
      maxProducts: null,
      maxUsers: 20,
      sortOrder: 3,
      isActive: true,
    })
  })

  it('shows real measures and says what is not measured', async () => {
    const monitoring: Monitoring = {
      measuredAt: '2026-12-19T10:00:00Z',
      process: {
        cpuUsagePercent: 3.5,
        cpuSampleMilliseconds: 250,
        workingSetBytes: 200 * 1024 * 1024,
        managedMemoryBytes: 50 * 1024 * 1024,
        processorCount: 8,
        startedAt: '2026-12-19T08:00:00Z',
      },
      databaseSizeBytes: null,
      requests: {
        since: '2026-12-19T08:00:00Z',
        total: 1200,
        withoutShop: 100,
      },
      shops: paged([
        {
          storeId: 7,
          name: 'Fashion Store',
          subdomain: 'fashion',
          status: 'Active',
          products: 12,
          orders: 4,
          customers: 3,
          members: 1,
          storageBytes: null,
          requests: 300,
        },
      ]),
      notMeasured: [
        'CPU et mémoire par boutique : toutes les boutiques partagent le même processus API.',
      ],
    }
    fakeApi({ 'GET /admin/monitoring': () => jsonResponse(monitoring) })
    renderRoutes(routes, '/admin/monitoring')

    expect(await screen.findByText('3,5 %')).toBeInTheDocument()
    expect(screen.getByText('200 Mo')).toBeInTheDocument()
    // Not measured: said, never replaced by a number.
    expect(screen.getAllByText('Non mesuré')).toHaveLength(2)
    expect(
      screen.getByText(/toutes les boutiques partagent le même processus API/)
    ).toBeInTheDocument()
  })

  it('opens a log line to read its source and exception', async () => {
    const line: SystemLog = {
      id: 1,
      timestamp: '2026-12-19T10:00:00Z',
      level: 'Error',
      category:
        'CleanArchitecture.Web.Infrastructure.ProblemDetailsExceptionHandler',
      message: 'Unexpected error on POST /api/v1/checkout',
      exception: 'System.InvalidOperationException: boom',
      storeId: 7,
      storeName: 'Fashion Store',
      requestPath: 'POST /api/v1/checkout',
    }
    fakeApi({ 'GET /admin/logs': () => jsonResponse(paged([line])) })
    const user = userEvent.setup()
    renderRoutes(routes, '/admin/logs')

    expect(await screen.findByText('Erreur')).toBeInTheDocument()
    await user.click(screen.getByRole('button', { name: /Unexpected error/ }))
    expect(
      screen.getByText('System.InvalidOperationException: boom')
    ).toBeInTheDocument()
  })
})

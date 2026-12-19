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
import type { PagedResult } from '@/types/api'
import type {
  CustomerDetails,
  CustomerFileOrder,
  CustomerListItem,
  CustomerNote,
} from './customers-api'

const service = [
  'orders.read',
  'orders.comment',
  'customers.read',
  'customers.manage',
]

function signIn(permissions = service) {
  const session = merchantSession()
  startSession({ ...session, store: { ...session.store!, permissions } })
}

function paged<T>(items: T[], total = items.length): PagedResult<T> {
  return { items, page: 1, pageSize: 20, total, totalPages: total ? 1 : 0 }
}

const sami: CustomerListItem = {
  id: 3,
  fullName: 'Sami Trabelsi',
  email: 'sami@mail.tn',
  phone: '+21698123456',
  isBlocked: false,
  orderCount: 2,
  totalSpent: 107,
  lastOrderAt: '2026-12-18T10:00:00Z',
  registeredAt: '2026-12-01T10:00:00Z',
}
const nadia: CustomerListItem = {
  ...sami,
  id: 4,
  fullName: 'Nadia Ferchichi',
  email: null,
  phone: '+21622111222',
  isBlocked: true,
  orderCount: 0,
  totalSpent: 0,
  lastOrderAt: null,
}

function details(overrides: Partial<CustomerDetails> = {}): CustomerDetails {
  return {
    id: 3,
    fullName: 'Sami Trabelsi',
    email: 'sami@mail.tn',
    phone: '+21698123456',
    isBlocked: false,
    blockedReason: null,
    registeredAt: '2026-12-01T10:00:00Z',
    orderCount: 2,
    deliveredOrderCount: 1,
    totalSpent: 107,
    lastOrderAt: '2026-12-18T10:00:00Z',
    addresses: [
      {
        id: 7,
        label: 'Maison',
        fullName: 'Sami Trabelsi',
        phone: '+21698123456',
        street: '12 rue de Marseille',
        city: 'Tunis',
        governorate: 'Tunis',
        postalCode: '1001',
        isDefault: true,
      },
    ],
    noteCount: 0,
    ...overrides,
  }
}

const history: CustomerFileOrder[] = [
  {
    number: 1002,
    reference: '#1002',
    placedAt: '2026-12-18T10:00:00Z',
    itemCount: 1,
    total: 57,
    status: 'Pending',
    paymentStatus: 'Pending',
  },
  {
    number: 1001,
    reference: '#1001',
    placedAt: '2026-12-10T10:00:00Z',
    itemCount: 2,
    total: 107,
    status: 'Delivered',
    paymentStatus: 'Paid',
  },
]

function serveCustomer(
  customer: CustomerDetails,
  extra = {},
  notes: CustomerNote[] = []
) {
  return fakeApi({
    'GET /customers/3': () => jsonResponse(customer),
    'GET /customers/3/orders': () => jsonResponse(paged(history)),
    'GET /customers/3/notes': () => jsonResponse(notes),
    'GET /notifications/unread-count': () => jsonResponse({ count: 0 }),
    ...extra,
  })
}

beforeEach(() => resetSessionForTests({ status: 'anonymous' }))
afterEach(() => {
  vi.unstubAllGlobals()
  resetSessionForTests()
})

describe('customer list', () => {
  it('shows the totals and the customers with their orders and status', async () => {
    signIn()
    const fetchMock = fakeApi({
      'GET /customers': ({ url }) =>
        jsonResponse(
          url.searchParams.get('status') === 'Blocked'
            ? paged([nadia])
            : url.searchParams.get('pageSize') === '1'
              ? paged([sami], 2)
              : paged([sami, nadia])
        ),
    })
    renderRoutes(routes, '/dashboard/customers')

    expect(
      await screen.findByRole('heading', { name: 'Clients' })
    ).toBeInTheDocument()
    const link = await screen.findByRole('link', { name: 'Sami Trabelsi' })
    expect(link).toHaveAttribute('href', '/dashboard/customers/3')
    const rows = screen.getAllByRole('row')
    expect(within(rows[1]).getByText('107,000 DT')).toBeInTheDocument()
    expect(within(rows[1]).getByText('Actif')).toBeInTheDocument()
    expect(within(rows[2]).getByText('Bloqué')).toBeInTheDocument()
    expect(screen.getByText('Total clients').nextSibling).toHaveTextContent('2')
    expect(screen.getByText('Clients bloqués').nextSibling).toHaveTextContent(
      '1'
    )
    expect(
      callsTo(fetchMock, 'GET /customers').some(
        ([input]) =>
          new URL(String(input)).searchParams.get('status') === 'Blocked'
      )
    ).toBe(true)
  })

  it('searches, filters and sorts', async () => {
    const user = userEvent.setup()
    signIn()
    const fetchMock = fakeApi({
      'GET /customers': () => jsonResponse(paged([sami])),
    })
    renderRoutes(routes, '/dashboard/customers')

    await user.type(
      await screen.findByRole('searchbox', { name: 'Rechercher un client' }),
      'sami'
    )
    await user.selectOptions(
      screen.getByRole('combobox', { name: 'Statut' }),
      'Blocked'
    )
    await user.selectOptions(
      screen.getByRole('combobox', { name: 'Trier par' }),
      'TotalSpent'
    )

    await vi.waitFor(() => {
      const params = new URL(
        String(callsTo(fetchMock, 'GET /customers').at(-1)![0])
      ).searchParams
      expect(params.get('search')).toBe('sami')
      expect(params.get('status')).toBe('Blocked')
      expect(params.get('sort')).toBe('TotalSpent')
    })
  })
})

describe('customer file', () => {
  it('shows the statistics, addresses and orders', async () => {
    signIn()
    serveCustomer(details())
    renderRoutes(routes, '/dashboard/customers/3')

    expect(
      await screen.findByRole('heading', { name: 'Sami Trabelsi' })
    ).toBeInTheDocument()
    expect(screen.getByText('Total dépensé').nextSibling).toHaveTextContent(
      '107,000 DT'
    )
    expect(screen.getByText('Livrées').nextSibling).toHaveTextContent('1')
    expect(screen.getByText(/12 rue de Marseille/)).toBeInTheDocument()
    expect(await screen.findByRole('link', { name: '#1002' })).toHaveAttribute(
      'href',
      '/dashboard/orders/1002'
    )
    expect(screen.getByText('Livrée')).toBeInTheDocument()
  })

  it('renames the customer, the e-mail stays the login', async () => {
    const user = userEvent.setup()
    signIn()
    const fetchMock = serveCustomer(details(), {
      'PUT /customers/3': () =>
        jsonResponse(details({ fullName: 'Sami Ben Trabelsi' })),
    })
    renderRoutes(routes, '/dashboard/customers/3')

    await user.click(
      await screen.findByRole('button', { name: 'Modifier le nom' })
    )
    const dialog = await screen.findByRole('dialog')
    expect(
      within(dialog).getByText(/ne se modifient pas ici/)
    ).toBeInTheDocument()
    const name = within(dialog).getByLabelText('Nom complet')
    await user.clear(name)
    await user.type(name, 'Sami Ben Trabelsi')
    await user.click(
      within(dialog).getByRole('button', { name: 'Enregistrer' })
    )

    expect(
      await screen.findByRole('heading', { name: 'Sami Ben Trabelsi' })
    ).toBeInTheDocument()
    expect(callsTo(fetchMock, 'PUT /customers/3')[0][1]?.body).toBe(
      JSON.stringify({ fullName: 'Sami Ben Trabelsi' })
    )
  })

  it('needs a reason to block, then can unblock', async () => {
    const user = userEvent.setup()
    signIn()
    let current = details()
    const fetchMock = serveCustomer(details(), {
      'GET /customers/3': () => jsonResponse(current),
      'POST /customers/3/block': () => {
        current = details({ isBlocked: true, blockedReason: 'Colis refusés' })
        return jsonResponse(current)
      },
      'POST /customers/3/unblock': () => {
        current = details()
        return jsonResponse(current)
      },
    })
    renderRoutes(routes, '/dashboard/customers/3')

    await user.click(await screen.findByRole('button', { name: 'Bloquer' }))
    let dialog = await screen.findByRole('dialog')
    await user.click(within(dialog).getByRole('button', { name: 'Bloquer' }))
    expect(within(dialog).getByRole('alert')).toHaveTextContent(
      'Indiquez la raison du blocage.'
    )
    expect(callsTo(fetchMock, 'POST /customers/3/block')).toHaveLength(0)

    await user.type(
      within(dialog).getByLabelText('Raison du blocage'),
      'Colis refusés'
    )
    await user.click(within(dialog).getByRole('button', { name: 'Bloquer' }))

    expect(await screen.findByText('Colis refusés')).toBeInTheDocument()
    expect(callsTo(fetchMock, 'POST /customers/3/block')[0][1]?.body).toBe(
      JSON.stringify({ reason: 'Colis refusés' })
    )

    await user.click(screen.getByRole('button', { name: 'Débloquer' }))
    dialog = await screen.findByRole('dialog')
    await user.click(within(dialog).getByRole('button', { name: 'Débloquer' }))

    expect(
      await screen.findByRole('button', { name: 'Bloquer' })
    ).toBeInTheDocument()
    expect(callsTo(fetchMock, 'POST /customers/3/unblock')).toHaveLength(1)
  })

  it('adds an internal note', async () => {
    const user = userEvent.setup()
    signIn()
    const note: CustomerNote = {
      id: 1,
      authorName: 'Amina Ben Ali',
      isMine: true,
      text: 'Préfère être appelé le soir',
      createdAt: '2026-12-18T12:00:00Z',
    }
    let notes: CustomerNote[] = []
    const fetchMock = serveCustomer(details(), {
      'GET /customers/3/notes': () => jsonResponse(notes),
      'POST /customers/3/notes': () => {
        notes = [note]
        return jsonResponse(note, 201)
      },
    })
    renderRoutes(routes, '/dashboard/customers/3')

    await user.type(
      await screen.findByLabelText('Nouvelle note'),
      'Préfère être appelé le soir'
    )
    await user.click(screen.getByRole('button', { name: 'Ajouter la note' }))

    expect(
      await screen.findByText('Préfère être appelé le soir')
    ).toBeInTheDocument()
    expect(callsTo(fetchMock, 'POST /customers/3/notes')[0][1]?.body).toBe(
      JSON.stringify({ text: 'Préfère être appelé le soir' })
    )
  })

  it('is read-only for a role without customers.manage', async () => {
    signIn(['orders.read', 'customers.read']) // Gestionnaire commandes
    serveCustomer(details())
    renderRoutes(routes, '/dashboard/customers/3')

    expect(
      await screen.findByRole('heading', { name: 'Sami Trabelsi' })
    ).toBeInTheDocument()
    expect(
      screen.queryByRole('button', { name: 'Modifier le nom' })
    ).not.toBeInTheDocument()
    expect(
      screen.queryByRole('button', { name: 'Bloquer' })
    ).not.toBeInTheDocument()
    expect(screen.queryByLabelText('Nouvelle note')).not.toBeInTheDocument()
  })

  it('says so when the customer is not in the shop', async () => {
    signIn()
    fakeApi({
      'GET /customers/99': () =>
        problemResponse(404, { detail: 'Client introuvable.' }),
    })
    renderRoutes(routes, '/dashboard/customers/99')

    expect(
      await screen.findByText("Ce client n'existe pas dans votre boutique.")
    ).toBeInTheDocument()
  })
})

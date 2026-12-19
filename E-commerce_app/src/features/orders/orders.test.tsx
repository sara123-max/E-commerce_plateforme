import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { screen, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { routes } from '@/app/router'
import { renderRoutes } from '@/test/render'
import {
  callsTo,
  captureDownloads,
  fakeApi,
  jsonResponse,
  pdfResponse,
  problemResponse,
} from '@/test/fake-api'
import { merchantSession } from '@/test/auth-fixtures'
import {
  resetSessionForTests,
  startSession,
} from '@/features/auth/session/session'
import type { PagedResult } from '@/types/api'
import type {
  MerchantOrder,
  MerchantOrderListItem,
  OrderComment,
  OrderStatusCount,
} from './orders-api'

const owner = [
  'orders.read',
  'orders.status.update',
  'orders.comment',
  'orders.invoice',
  'customers.read',
]

function signIn(permissions = owner) {
  const session = merchantSession()
  startSession({ ...session, store: { ...session.store!, permissions } })
}

function paged<T>(items: T[], totalPages = 1): PagedResult<T> {
  return { items, page: 1, pageSize: 20, total: items.length, totalPages }
}

const row = (
  overrides: Partial<MerchantOrderListItem> = {}
): MerchantOrderListItem => ({
  number: 1001,
  reference: '#1001',
  placedAt: '2026-12-18T10:00:00Z',
  customerName: 'Sami Trabelsi',
  shippingCity: 'Tunis',
  shippingGovernorate: 'Tunis',
  itemCount: 2,
  total: 107,
  paymentMethod: 'CashOnDelivery',
  paymentStatus: 'Pending',
  status: 'Pending',
  ...overrides,
})

const counts: OrderStatusCount[] = [
  { status: 'Pending', count: 1 },
  { status: 'Confirmed', count: 1 },
  { status: 'Preparing', count: 0 },
  { status: 'Shipped', count: 0 },
  { status: 'Delivered', count: 0 },
  { status: 'Cancelled', count: 0 },
  { status: 'Returned', count: 0 },
]

function order(overrides: Partial<MerchantOrder> = {}): MerchantOrder {
  return {
    number: 1001,
    reference: '#1001',
    placedAt: '2026-12-18T10:00:00Z',
    status: 'Pending',
    nextStatuses: ['Confirmed', 'Cancelled'],
    paymentMethod: 'CashOnDelivery',
    paymentStatus: 'Pending',
    paidAt: null,
    customer: {
      id: 3,
      fullName: 'Sami Trabelsi',
      email: 'sami@mail.tn',
      phone: null,
      isBlocked: false,
    },
    items: [
      {
        productId: 5,
        variantId: null,
        productName: 'Chemise en lin',
        variantLabel: null,
        sku: 'CH-01',
        unitPrice: 50,
        quantity: 2,
        lineTotal: 100,
        imageUrl: null,
      },
    ],
    subtotal: 100,
    discount: 0,
    couponCode: null,
    deliveryFee: 7,
    total: 107,
    deliveryMethodName: 'Standard',
    deliveryEstimatedDelay: '2 à 4 jours',
    shippingAddress: {
      fullName: 'Sami Trabelsi',
      phone: '+21698123456',
      street: '12 rue de Marseille',
      city: 'Tunis',
      governorate: 'Tunis',
      postalCode: '1001',
    },
    customerNote: 'Sonnez deux fois',
    stockDeductedAt: null,
    stockRestoredAt: null,
    history: [
      {
        fromStatus: null,
        toStatus: 'Pending',
        changedAt: '2026-12-18T10:00:00Z',
        changedBy: 'Client',
        note: null,
      },
    ],
    commentCount: 0,
    ...overrides,
  }
}

const confirmed = order({
  status: 'Confirmed',
  nextStatuses: ['Preparing', 'Cancelled'],
  stockDeductedAt: '2026-12-18T11:00:00Z',
  history: [
    ...order().history,
    {
      fromStatus: 'Pending',
      toStatus: 'Confirmed',
      changedAt: '2026-12-18T11:00:00Z',
      changedBy: 'Amina Ben Ali',
      note: 'Client rappelé',
    },
  ],
})

function serveOrder(
  details: MerchantOrder,
  extra = {},
  comments: OrderComment[] = []
) {
  return fakeApi({
    'GET /orders/1001': () => jsonResponse(details),
    'GET /orders/1001/comments': () => jsonResponse(comments),
    'GET /notifications/unread-count': () => jsonResponse({ count: 0 }),
    ...extra,
  })
}

beforeEach(() => resetSessionForTests({ status: 'anonymous' }))
afterEach(() => {
  vi.unstubAllGlobals()
  vi.restoreAllMocks()
  resetSessionForTests()
})

describe('order list', () => {
  it('shows the orders with status tabs and filters by status', async () => {
    const user = userEvent.setup()
    signIn()
    const fetchMock = fakeApi({
      'GET /orders': ({ url }) =>
        jsonResponse(
          paged(
            url.searchParams.get('status') === 'Confirmed'
              ? [row({ number: 1002, reference: '#1002', status: 'Confirmed' })]
              : [
                  row(),
                  row({
                    number: 1002,
                    reference: '#1002',
                    status: 'Confirmed',
                  }),
                ]
          )
        ),
      'GET /orders/status-counts': () => jsonResponse(counts),
      'GET /notifications/unread-count': () => jsonResponse({ count: 0 }),
    })
    renderRoutes(routes, '/dashboard/orders')

    expect(
      await screen.findByRole('heading', { name: 'Commandes' })
    ).toBeInTheDocument()
    const link = await screen.findByRole('link', { name: '#1001' })
    expect(link).toHaveAttribute('href', '/dashboard/orders/1001')
    expect(screen.getAllByText('107,000 DT')).toHaveLength(2)
    expect(screen.getByRole('tab', { name: 'Toutes (2)' })).toHaveAttribute(
      'aria-selected',
      'true'
    )

    await user.click(screen.getByRole('tab', { name: 'Confirmée (1)' }))

    expect(
      await screen.findByRole('tab', { name: 'Confirmée (1)' })
    ).toHaveAttribute('aria-selected', 'true')
    await vi.waitFor(() =>
      expect(
        screen.queryByRole('link', { name: '#1001' })
      ).not.toBeInTheDocument()
    )
    const last = callsTo(fetchMock, 'GET /orders').at(-1)!
    expect(new URL(String(last[0])).searchParams.get('status')).toBe(
      'Confirmed'
    )
  })

  it('searches and filters by dates', async () => {
    const user = userEvent.setup()
    signIn()
    const fetchMock = fakeApi({
      'GET /orders': () => jsonResponse(paged([row()])),
      'GET /orders/status-counts': () => jsonResponse(counts),
    })
    renderRoutes(routes, '/dashboard/orders')

    await user.type(
      await screen.findByRole('searchbox', { name: 'Rechercher une commande' }),
      'amina'
    )
    await vi.waitFor(() => {
      const last = callsTo(fetchMock, 'GET /orders').at(-1)!
      expect(new URL(String(last[0])).searchParams.get('search')).toBe('amina')
    })

    const from = screen.getByLabelText('Du')
    await user.type(from, '2026-12-01')
    await vi.waitFor(() => {
      const last = callsTo(fetchMock, 'GET /orders').at(-1)!
      expect(new URL(String(last[0])).searchParams.get('from')).toBe(
        '2026-12-01'
      )
    })
  })

  it('says when there is no order', async () => {
    signIn()
    fakeApi({
      'GET /orders': () => jsonResponse(paged([])),
      'GET /orders/status-counts': () =>
        jsonResponse(counts.map((c) => ({ ...c, count: 0 }))),
    })
    renderRoutes(routes, '/dashboard/orders')

    expect(
      await screen.findByText('Aucune commande pour le moment.')
    ).toBeInTheDocument()
  })

  it('is in the menu only for roles that read orders', async () => {
    signIn(['products.read'])
    fakeApi({
      'GET /stock/summary': () =>
        jsonResponse({ lowCount: 0, outOfStockCount: 0 }),
    })
    renderRoutes(routes, '/dashboard')

    const menu = await screen.findByRole('navigation', {
      name: 'Menu principal',
    })
    expect(
      within(menu).queryByRole('link', { name: /Commandes/ })
    ).not.toBeInTheDocument()
    expect(
      within(menu).queryByRole('link', { name: /Clients/ })
    ).not.toBeInTheDocument()
  })
})

describe('order details', () => {
  it('shows the order as placed, with customer, delivery, payment and history', async () => {
    signIn()
    serveOrder(confirmed)
    renderRoutes(routes, '/dashboard/orders/1001')

    expect(
      await screen.findByRole('heading', { name: 'Commande #1001' })
    ).toBeInTheDocument()
    expect(
      screen.getByRole('link', { name: 'Chemise en lin' })
    ).toHaveAttribute('href', '/dashboard/products/5')
    expect(screen.getByText('50,000 DT × 2')).toBeInTheDocument()
    expect(screen.getByText('107,000 DT')).toBeInTheDocument()
    expect(screen.getByRole('link', { name: 'Sami Trabelsi' })).toHaveAttribute(
      'href',
      '/dashboard/customers/3'
    )
    expect(screen.getByText('Sonnez deux fois')).toBeInTheDocument()
    const progress = screen.getByRole('list', {
      name: 'Avancement de la commande',
    })
    const steps = within(progress).getAllByRole('listitem')
    expect(
      steps.find((li) => li.getAttribute('aria-current') === 'step')
    ).toHaveTextContent('Confirmée (étape actuelle)')
    expect(
      within(progress).getByText('En attente').closest('li')
    ).toHaveTextContent('(fait)')
    expect(
      within(progress).getByText('Livrée').closest('li')
    ).toHaveTextContent('(à venir)')
    expect(screen.getByText(/Stock retiré le/)).toBeInTheDocument()
    expect(screen.getByText('« Client rappelé »')).toBeInTheDocument()
    expect(screen.getByText(/· Amina Ben Ali$/)).toBeInTheDocument() // who changed it
    expect(
      screen.getByRole('button', { name: 'Passer en préparation' })
    ).toBeInTheDocument()
    expect(
      screen.getByRole('button', { name: 'Annuler la commande' })
    ).toBeInTheDocument()
  })

  it('confirms a pending order after saying the stock will be taken', async () => {
    const user = userEvent.setup()
    signIn()
    const fetchMock = serveOrder(order(), {
      'POST /orders/1001/status': () =>
        jsonResponse({ order: confirmed, notices: [] }),
    })
    renderRoutes(routes, '/dashboard/orders/1001')

    await user.click(
      await screen.findByRole('button', { name: 'Passer à la confirmation' })
    )
    const dialog = await screen.findByRole('dialog')
    expect(
      within(dialog).getByText('2 articles seront retirés du stock maintenant.')
    ).toBeInTheDocument()
    expect(
      within(dialog).getByText('Le client sera prévenu.')
    ).toBeInTheDocument()
    await user.type(
      within(dialog).getByLabelText('Note (facultatif)'),
      'Client rappelé'
    )
    await user.click(
      within(dialog).getByRole('button', { name: 'Passer à la confirmation' })
    )

    await vi.waitFor(() =>
      expect(screen.queryByRole('dialog')).not.toBeInTheDocument()
    )
    expect(callsTo(fetchMock, 'POST /orders/1001/status')[0][1]?.body).toBe(
      JSON.stringify({
        from: 'Pending',
        to: 'Confirmed',
        note: 'Client rappelé',
        restock: null,
      })
    )
    expect(
      await screen.findByRole('button', { name: 'Passer en préparation' })
    ).toBeInTheDocument()
  })

  it('shows why the change was refused and keeps the dialog open', async () => {
    const user = userEvent.setup()
    signIn()
    serveOrder(order(), {
      'POST /orders/1001/status': () =>
        problemResponse(400, {
          detail: '« Chemise en lin » : stock insuffisant (1 disponible).',
        }),
    })
    renderRoutes(routes, '/dashboard/orders/1001')

    await user.click(
      await screen.findByRole('button', { name: 'Passer à la confirmation' })
    )
    const dialog = await screen.findByRole('dialog')
    await user.click(
      within(dialog).getByRole('button', { name: 'Passer à la confirmation' })
    )

    expect(await within(dialog).findByRole('alert')).toHaveTextContent(
      'stock insuffisant'
    )
  })

  it('reloads the order when someone else changed it meanwhile', async () => {
    const user = userEvent.setup()
    signIn()
    let current = order()
    const fetchMock = serveOrder(order(), {
      'GET /orders/1001': () => jsonResponse(current),
      'POST /orders/1001/status': () => {
        current = confirmed
        return problemResponse(409, {
          detail:
            'La commande #1001 est maintenant « Confirmée ». Rechargez la page avant de la modifier.',
        })
      },
    })
    renderRoutes(routes, '/dashboard/orders/1001')

    await user.click(
      await screen.findByRole('button', { name: 'Annuler la commande' })
    )
    const dialog = await screen.findByRole('dialog')
    await user.click(
      within(dialog).getByRole('button', { name: 'Annuler la commande' })
    )

    await vi.waitFor(() =>
      expect(screen.queryByRole('dialog')).not.toBeInTheDocument()
    )
    expect(
      await screen.findByRole('button', { name: 'Passer en préparation' })
    ).toBeInTheDocument()
    expect(
      callsTo(fetchMock, 'GET /orders/1001').length
    ).toBeGreaterThanOrEqual(2)
  })

  it('asks whether a returned order goes back to stock', async () => {
    const user = userEvent.setup()
    signIn()
    const delivered = order({
      status: 'Delivered',
      nextStatuses: ['Returned'],
      paymentStatus: 'Paid',
      paidAt: '2026-12-20T10:00:00Z',
      stockDeductedAt: '2026-12-18T11:00:00Z',
    })
    const fetchMock = serveOrder(delivered, {
      'POST /orders/1001/status': () =>
        jsonResponse({
          order: { ...delivered, status: 'Returned', nextStatuses: [] },
          notices: [],
        }),
    })
    renderRoutes(routes, '/dashboard/orders/1001')

    await user.click(
      await screen.findByRole('button', { name: 'Enregistrer un retour' })
    )
    const dialog = await screen.findByRole('dialog')
    const restock = within(dialog).getByRole('checkbox', {
      name: /Remettre en stock/,
    })
    expect(restock).toBeChecked()
    expect(
      within(dialog).getByText('Le paiement sera enregistré comme remboursé.')
    ).toBeInTheDocument()

    await user.click(restock)
    expect(
      within(dialog).getByText('Les articles ne seront pas remis en stock.')
    ).toBeInTheDocument()
    await user.click(
      within(dialog).getByRole('button', { name: 'Enregistrer un retour' })
    )

    await vi.waitFor(() =>
      expect(callsTo(fetchMock, 'POST /orders/1001/status')).toHaveLength(1)
    )
    expect(
      JSON.parse(
        String(callsTo(fetchMock, 'POST /orders/1001/status')[0][1]?.body)
      )
    ).toMatchObject({
      from: 'Delivered',
      to: 'Returned',
      restock: false,
    })
  })

  it('downloads the receipt as a PDF', async () => {
    const user = userEvent.setup()
    signIn()
    const downloads = captureDownloads()
    const fetchMock = serveOrder(order(), {
      'GET /orders/1001/receipt': () => pdfResponse(),
    })
    renderRoutes(routes, '/dashboard/orders/1001')

    await user.click(
      await screen.findByRole('button', { name: 'Bon de commande (PDF)' })
    )

    await vi.waitFor(() =>
      expect(downloads.names).toEqual(['bon-de-commande-1001.pdf'])
    )
    expect(callsTo(fetchMock, 'GET /orders/1001/receipt')).toHaveLength(1)
    expect(downloads.createObjectURL.mock.calls[0][0].type).toBe(
      'application/pdf'
    )
  })

  it('adds an internal comment', async () => {
    const user = userEvent.setup()
    signIn()
    const comment: OrderComment = {
      id: 1,
      authorName: 'Amina Ben Ali',
      isMine: true,
      text: 'Livrer après 17 h',
      createdAt: '2026-12-18T12:00:00Z',
    }
    let comments: OrderComment[] = []
    const fetchMock = serveOrder(order(), {
      'GET /orders/1001/comments': () => jsonResponse(comments),
      'POST /orders/1001/comments': () => {
        comments = [comment]
        return jsonResponse(comment, 201)
      },
    })
    renderRoutes(routes, '/dashboard/orders/1001')

    expect(await screen.findByText(/Aucun commentaire/)).toBeInTheDocument()
    await user.click(screen.getByRole('button', { name: 'Ajouter' }))
    expect(screen.getByRole('alert')).toHaveTextContent(
      'Écrivez un commentaire.'
    )
    expect(callsTo(fetchMock, 'POST /orders/1001/comments')).toHaveLength(0)

    await user.type(
      screen.getByLabelText('Nouveau commentaire'),
      '  Livrer après 17 h '
    )
    await user.click(screen.getByRole('button', { name: 'Ajouter' }))

    expect(await screen.findByText('Livrer après 17 h')).toBeInTheDocument()
    expect(callsTo(fetchMock, 'POST /orders/1001/comments')[0][1]?.body).toBe(
      JSON.stringify({ text: 'Livrer après 17 h' })
    )
  })

  it('shows only what the role can do', async () => {
    signIn(['orders.read', 'orders.comment', 'customers.read']) // Service client
    serveOrder(order())
    renderRoutes(routes, '/dashboard/orders/1001')

    expect(
      await screen.findByRole('heading', { name: 'Commande #1001' })
    ).toBeInTheDocument()
    expect(
      screen.queryByRole('button', { name: 'Passer à la confirmation' })
    ).not.toBeInTheDocument()
    expect(
      screen.queryByRole('button', { name: 'Bon de commande (PDF)' })
    ).not.toBeInTheDocument()
    expect(
      await screen.findByLabelText('Nouveau commentaire')
    ).toBeInTheDocument()
  })

  it('says so when the order is not in the shop', async () => {
    signIn()
    fakeApi({
      'GET /orders/9999': () =>
        problemResponse(404, { detail: 'Commande introuvable.' }),
    })
    renderRoutes(routes, '/dashboard/orders/9999')

    expect(
      await screen.findByText(
        "Cette commande n'existe pas dans votre boutique."
      )
    ).toBeInTheDocument()
  })
})

describe('order list: actions menu next to the status', () => {
  function serveList(rows: MerchantOrderListItem[], extra = {}) {
    return fakeApi({
      'GET /orders': () => jsonResponse(paged(rows)),
      'GET /orders/status-counts': () => jsonResponse(counts),
      'GET /notifications/unread-count': () => jsonResponse({ count: 0 }),
      ...extra,
    })
  }

  async function openMenu(user: ReturnType<typeof userEvent.setup>) {
    await user.click(
      await screen.findByRole('button', {
        name: 'Actions de la commande #1001',
      })
    )
    return screen.findByRole('menu')
  }

  it('moves an order to its next step without opening it', async () => {
    const user = userEvent.setup()
    signIn()
    const fetchMock = serveList([row({ status: 'Confirmed' })], {
      'POST /orders/1001/status': () =>
        jsonResponse({
          order: order({
            status: 'Preparing',
            nextStatuses: ['Shipped', 'Cancelled'],
          }),
          notices: [],
        }),
    })
    renderRoutes(routes, '/dashboard/orders')

    const menu = await openMenu(user)
    const items = within(menu).getAllByRole('menuitem')
    expect(items.map((item) => item.textContent)).toEqual([
      'Passer en préparation',
      'Annuler la commande',
      'Voir les détails',
    ])
    await user.click(items[0])

    await vi.waitFor(() =>
      expect(callsTo(fetchMock, 'POST /orders/1001/status')).toHaveLength(1)
    )
    expect(callsTo(fetchMock, 'POST /orders/1001/status')[0][1]?.body).toBe(
      JSON.stringify({
        from: 'Confirmed',
        to: 'Preparing',
        note: null,
        restock: null,
      })
    )
  })

  it.each([
    ['Pending', 'Passer à la confirmation'],
    ['Preparing', "Passer à l'expédition"],
    ['Shipped', 'Passer à la livraison'],
  ] as const)('offers the next step of a %s order', async (status, label) => {
    const user = userEvent.setup()
    signIn()
    serveList([row({ status })])
    renderRoutes(routes, '/dashboard/orders')

    const menu = await openMenu(user)
    expect(within(menu).getAllByRole('menuitem')[0]).toHaveTextContent(label)
  })

  it('cancels after confirmation', async () => {
    const user = userEvent.setup()
    signIn()
    const fetchMock = serveList([row()], {
      'POST /orders/1001/status': () =>
        jsonResponse({
          order: order({ status: 'Cancelled', nextStatuses: [] }),
          notices: [],
        }),
    })
    renderRoutes(routes, '/dashboard/orders')

    const menu = await openMenu(user)
    await user.click(
      within(menu).getByRole('menuitem', { name: 'Annuler la commande' })
    )
    const dialog = await screen.findByRole('dialog')
    expect(dialog).toHaveTextContent('rien ne change dans le stock')
    expect(callsTo(fetchMock, 'POST /orders/1001/status')).toHaveLength(0)
    await user.click(
      within(dialog).getByRole('button', { name: 'Annuler la commande' })
    )

    await vi.waitFor(() =>
      expect(callsTo(fetchMock, 'POST /orders/1001/status')).toHaveLength(1)
    )
    expect(
      JSON.parse(
        String(callsTo(fetchMock, 'POST /orders/1001/status')[0][1]?.body)
      )
    ).toMatchObject({ from: 'Pending', to: 'Cancelled' })
  })

  it('records a return of a delivered order, without restocking if unticked', async () => {
    const user = userEvent.setup()
    signIn()
    const fetchMock = serveList(
      [row({ status: 'Delivered', paymentStatus: 'Paid' })],
      {
        'POST /orders/1001/status': () =>
          jsonResponse({
            order: order({ status: 'Returned', nextStatuses: [] }),
            notices: [],
          }),
      }
    )
    renderRoutes(routes, '/dashboard/orders')

    const menu = await openMenu(user)
    expect(
      within(menu)
        .getAllByRole('menuitem')
        .map((item) => item.textContent)
    ).toEqual(['Marquer comme retournée', 'Voir les détails'])
    await user.click(
      within(menu).getByRole('menuitem', { name: 'Marquer comme retournée' })
    )
    const dialog = await screen.findByRole('dialog')
    await user.click(
      within(dialog).getByRole('checkbox', { name: /Remettre en stock/ })
    )
    await user.click(
      within(dialog).getByRole('button', { name: 'Marquer comme retournée' })
    )

    await vi.waitFor(() =>
      expect(callsTo(fetchMock, 'POST /orders/1001/status')).toHaveLength(1)
    )
    expect(
      JSON.parse(
        String(callsTo(fetchMock, 'POST /orders/1001/status')[0][1]?.body)
      )
    ).toMatchObject({ from: 'Delivered', to: 'Returned', restock: false })
  })

  it('opens the details', async () => {
    const user = userEvent.setup()
    signIn()
    serveList([row()], {
      'GET /orders/1001': () => jsonResponse(order()),
      'GET /orders/1001/comments': () => jsonResponse([]),
    })
    renderRoutes(routes, '/dashboard/orders')

    const menu = await openMenu(user)
    await user.click(
      within(menu).getByRole('menuitem', { name: 'Voir les détails' })
    )

    expect(
      await screen.findByRole('heading', { name: 'Commande #1001' })
    ).toBeInTheDocument()
  })

  it('only offers the details to a role that cannot change statuses', async () => {
    const user = userEvent.setup()
    signIn(['orders.read', 'orders.comment', 'customers.read'])
    serveList([row()])
    renderRoutes(routes, '/dashboard/orders')

    const menu = await openMenu(user)
    expect(
      within(menu)
        .getAllByRole('menuitem')
        .map((item) => item.textContent)
    ).toEqual(['Voir les détails'])
  })
})

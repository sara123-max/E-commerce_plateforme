import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { screen, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { renderRoutes } from '@/test/render'
import {
  callsTo,
  captureDownloads,
  fakeApi,
  jsonResponse,
  pdfResponse,
  problemResponse,
} from '@/test/fake-api'
import { setCurrentShop } from '../shop'
import { storefrontRoutes } from '../router'
import { resetCustomerSessionForTests } from '../customer/customer-session'
import type { CustomerAddress } from '../customer/addresses-api'
import type { CustomerOrder, CustomerOrderSummary } from '../orders/orders-api'

const shop = {
  name: 'Fashion Store',
  subdomain: 'fashion',
  description: null,
  logoUrl: null,
  phone: null,
  email: null,
  address: null,
  currency: 'TND',
}

const signedIn = {
  status: 'authenticated' as const,
  session: {
    accessToken: 'customer-token',
    accessTokenExpiresAt: '2030-01-01T00:00:00Z',
    customer: {
      fullName: 'Sami Trabelsi',
      email: 'sami@mail.tn',
      phone: null,
    },
  },
}

const emptyCart = { lines: [], itemCount: 0, subtotal: 0, canCheckout: false }

const summary: CustomerOrderSummary = {
  number: 1002,
  reference: '#1002',
  placedAt: '2026-12-18T10:00:00Z',
  status: 'Confirmed',
  total: 107,
  itemCount: 2,
}

const order: CustomerOrder = {
  number: 1002,
  reference: '#1002',
  placedAt: '2026-12-18T10:00:00Z',
  status: 'Confirmed',
  paymentMethod: 'CashOnDelivery',
  paymentStatus: 'Pending',
  items: [
    {
      productId: 5,
      productName: 'Chemise en lin',
      variantLabel: 'M / Beige',
      unitPrice: 50,
      quantity: 2,
      lineTotal: 100,
      imageUrl: null,
    },
  ],
  subtotal: 100,
  discount: 0,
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
  note: 'Sonnez deux fois',
  history: [
    { status: 'Pending', changedAt: '2026-12-18T10:00:00Z' },
    { status: 'Confirmed', changedAt: '2026-12-18T11:00:00Z' },
  ],
}

const home: CustomerAddress = {
  id: 7,
  label: 'Maison',
  fullName: 'Sami Trabelsi',
  phone: '+21698123456',
  street: '12 rue de Marseille',
  city: 'Tunis',
  governorate: 'Tunis',
  postalCode: '1001',
  isDefault: true,
}
const office: CustomerAddress = {
  ...home,
  id: 8,
  label: 'Bureau',
  street: 'Les Berges du Lac',
  postalCode: '1053',
  isDefault: false,
}

function paged<T>(items: T[], page = 1, totalPages = 1) {
  return { items, page, pageSize: 10, total: items.length, totalPages }
}

const base = {
  'GET /storefront': () => jsonResponse(shop),
  'GET /storefront/cart': () => jsonResponse(emptyCart),
}

beforeEach(() => {
  window.localStorage.clear()
  setCurrentShop('fashion')
  resetCustomerSessionForTests(signedIn)
})

afterEach(() => {
  vi.unstubAllGlobals()
  setCurrentShop(null)
  resetCustomerSessionForTests({ status: 'anonymous' })
})

describe('espace client: orders', () => {
  it('opens on the order list and shows one order with its tracking', async () => {
    const user = userEvent.setup()
    fakeApi({
      ...base,
      'GET /storefront/account/orders': () => jsonResponse(paged([summary])),
      'GET /storefront/account/orders/1002': () => jsonResponse(order),
    })
    renderRoutes(storefrontRoutes, '/account')

    expect(
      await screen.findByRole('heading', { name: 'Mes commandes' })
    ).toBeInTheDocument()
    const link = await screen.findByRole('link', { name: /Commande #1002/ })
    expect(link).toHaveTextContent('2 articles')
    expect(link).toHaveTextContent('Confirmée')
    expect(link).toHaveTextContent('107,000 DT')

    await user.click(link)

    expect(
      await screen.findByRole('heading', { name: 'Commande #1002' })
    ).toBeInTheDocument()
    // Tracking: received and confirmed are done, confirmed is the current step.
    const tracking = screen.getByRole('region', { name: 'Suivi' })
    expect(within(tracking).getByText(/Reçue/)).toHaveTextContent('(fait)')
    expect(
      within(tracking)
        .getAllByRole('listitem')
        .find((li) => li.getAttribute('aria-current') === 'step')
    ).toHaveTextContent('Confirmée')
    expect(within(tracking).getByText(/Livrée/)).toHaveTextContent('(à venir)')

    expect(screen.getByText('Chemise en lin')).toBeInTheDocument()
    expect(screen.getByText('Délai estimé : 2 à 4 jours')).toBeInTheDocument()
    expect(screen.getByText('Sonnez deux fois')).toBeInTheDocument()
    expect(
      screen.getByText('À payer à la livraison · 107,000 DT en espèces')
    ).toBeInTheDocument()
  })

  it('invites to shop when there is no order yet', async () => {
    fakeApi({
      ...base,
      'GET /storefront/account/orders': () => jsonResponse(paged([])),
    })
    renderRoutes(storefrontRoutes, '/account/orders')

    expect(
      await screen.findByText('Vous n’avez pas encore de commande')
    ).toBeInTheDocument()
    expect(
      screen.getByRole('link', { name: 'Découvrir la boutique' })
    ).toHaveAttribute('href', '/products')
  })

  it('asks the next page of orders', async () => {
    const user = userEvent.setup()
    const fetchMock = fakeApi({
      ...base,
      'GET /storefront/account/orders': () =>
        jsonResponse(paged([summary], 1, 2)),
    })
    renderRoutes(storefrontRoutes, '/account/orders')

    await user.click(await screen.findByRole('button', { name: /Suivantes/ }))

    await vi.waitFor(() =>
      expect(
        callsTo(fetchMock, 'GET /storefront/account/orders').some(([url]) =>
          String(url).includes('page=2')
        )
      ).toBe(true)
    )
  })

  it('shows the history of a cancelled order', async () => {
    fakeApi({
      ...base,
      'GET /storefront/account/orders/1002': () =>
        jsonResponse({
          ...order,
          status: 'Cancelled',
          history: [
            { status: 'Pending', changedAt: '2026-12-18T10:00:00Z' },
            { status: 'Cancelled', changedAt: '2026-12-18T12:00:00Z' },
          ],
        }),
    })
    renderRoutes(storefrontRoutes, '/account/orders/1002')

    const tracking = await screen.findByRole('region', { name: 'Suivi' })
    expect(within(tracking).getAllByRole('listitem')).toHaveLength(2)
    expect(tracking).toHaveTextContent('Annulée')
  })

  it('says so when the order is not the customer’s', async () => {
    fakeApi({
      ...base,
      'GET /storefront/account/orders/1003': () =>
        problemResponse(404, { title: 'Commande introuvable.' }),
    })
    renderRoutes(storefrontRoutes, '/account/orders/1003')

    expect(
      await screen.findByText('Cette commande n’existe pas dans votre compte.')
    ).toBeInTheDocument()
  })
})

describe('espace client: addresses', () => {
  it('lists the addresses with the default one marked', async () => {
    fakeApi({
      ...base,
      'GET /storefront/account/addresses': () => jsonResponse([home, office]),
    })
    renderRoutes(storefrontRoutes, '/account/addresses')

    const items = within(
      await screen.findByRole('list', { name: 'Adresses' })
    ).getAllByRole('listitem')
    expect(items[0]).toHaveTextContent('Maison')
    expect(items[0]).toHaveTextContent('Par défaut')
    expect(
      within(items[0]).queryByRole('button', { name: /par défaut/ })
    ).not.toBeInTheDocument()
    expect(items[1]).toHaveTextContent('Les Berges du Lac')
  })

  it('adds an address', async () => {
    const user = userEvent.setup()
    let list: CustomerAddress[] = []
    const fetchMock = fakeApi({
      ...base,
      'GET /storefront/account/addresses': () => jsonResponse(list),
      'GET /storefront/governorates': () => jsonResponse(['Ariana', 'Tunis']),
      'POST /storefront/account/addresses': ({ body }) => {
        const created = { ...(body as CustomerAddress), id: 9 }
        list = [created]
        return jsonResponse(created, 201)
      },
    })
    renderRoutes(storefrontRoutes, '/account/addresses')

    expect(
      await screen.findByText('Aucune adresse enregistrée')
    ).toBeInTheDocument()
    await user.click(
      screen.getByRole('button', { name: 'Ajouter une adresse' })
    )
    // The customer's name is filled in.
    expect(screen.getByLabelText('Nom du destinataire')).toHaveValue(
      'Sami Trabelsi'
    )
    await user.type(screen.getByLabelText('Téléphone'), '98123456')
    await user.type(
      screen.getByLabelText('Adresse'),
      '5 avenue Habib Bourguiba'
    )
    await user.type(screen.getByLabelText('Ville'), 'Ariana')
    await user.selectOptions(
      await screen.findByLabelText('Gouvernorat'),
      'Ariana'
    )
    await user.click(screen.getByRole('button', { name: /Enregistrer/ }))

    expect(
      await screen.findByText(/5 avenue Habib Bourguiba/)
    ).toBeInTheDocument()
    const [, init] = callsTo(fetchMock, 'POST /storefront/account/addresses')[0]
    expect(JSON.parse(String(init?.body))).toMatchObject({
      fullName: 'Sami Trabelsi',
      street: '5 avenue Habib Bourguiba',
      governorate: 'Ariana',
      label: null,
    })
  })

  it('makes another address the default one', async () => {
    const user = userEvent.setup()
    const fetchMock = fakeApi({
      ...base,
      'GET /storefront/account/addresses': () => jsonResponse([home, office]),
      'PUT /storefront/account/addresses/8': ({ body }) =>
        jsonResponse({ ...(body as CustomerAddress), id: 8 }),
    })
    renderRoutes(storefrontRoutes, '/account/addresses')

    await user.click(
      await screen.findByRole('button', { name: 'Utiliser Bureau par défaut' })
    )

    await vi.waitFor(() =>
      expect(
        callsTo(fetchMock, 'PUT /storefront/account/addresses/8')
      ).toHaveLength(1)
    )
    const [, init] = callsTo(
      fetchMock,
      'PUT /storefront/account/addresses/8'
    )[0]
    expect(JSON.parse(String(init?.body))).toEqual({
      label: 'Bureau',
      fullName: 'Sami Trabelsi',
      phone: '+21698123456',
      street: 'Les Berges du Lac',
      city: 'Tunis',
      governorate: 'Tunis',
      postalCode: '1053',
      isDefault: true,
    })
  })

  it('deletes an address after confirmation', async () => {
    const user = userEvent.setup()
    let list = [home, office]
    const fetchMock = fakeApi({
      ...base,
      'GET /storefront/account/addresses': () => jsonResponse(list),
      'DELETE /storefront/account/addresses/8': () => {
        list = [home]
        return new Response(null, { status: 204 })
      },
    })
    renderRoutes(storefrontRoutes, '/account/addresses')

    await user.click(
      await screen.findByRole('button', { name: 'Supprimer l’adresse Bureau' })
    )
    await user.click(
      within(await screen.findByRole('dialog')).getByRole('button', {
        name: 'Supprimer',
      })
    )

    await vi.waitFor(() =>
      expect(screen.queryByText(/Les Berges du Lac/)).not.toBeInTheDocument()
    )
    expect(
      callsTo(fetchMock, 'DELETE /storefront/account/addresses/8')
    ).toHaveLength(1)
  })
})

describe('espace client: profile', () => {
  it('changes the name and keeps the login e-mail read-only', async () => {
    const user = userEvent.setup()
    const fetchMock = fakeApi({
      ...base,
      'PUT /storefront/account/me': ({ body }) =>
        jsonResponse({
          fullName: (body as { fullName: string }).fullName,
          email: 'sami@mail.tn',
          phone: null,
        }),
    })
    renderRoutes(storefrontRoutes, '/account/profile')

    const name = await screen.findByLabelText('Nom complet')
    expect(screen.getByText('sami@mail.tn')).toBeInTheDocument()
    expect(screen.getByRole('button', { name: 'Enregistrer' })).toBeDisabled()

    await user.clear(name)
    await user.type(name, 'Sami Ben Salah')
    await user.click(screen.getByRole('button', { name: 'Enregistrer' }))

    expect(
      await screen.findByText('Bonjour Sami Ben Salah · sami@mail.tn')
    ).toBeInTheDocument()
    const [, init] = callsTo(fetchMock, 'PUT /storefront/account/me')[0]
    expect(JSON.parse(String(init?.body))).toEqual({
      fullName: 'Sami Ben Salah',
    })
  })
})

describe('espace client: order receipt', () => {
  afterEach(() => vi.restoreAllMocks())

  it('downloads the "bon de commande" of an order', async () => {
    const user = userEvent.setup()
    const downloads = captureDownloads()
    const fetchMock = fakeApi({
      ...base,
      'GET /storefront/account/orders/1002': () => jsonResponse(order),
      'GET /storefront/account/orders/1002/receipt': () => pdfResponse(),
    })
    renderRoutes(storefrontRoutes, '/account/orders/1002')

    await user.click(
      await screen.findByRole('button', { name: 'Bon de commande (PDF)' })
    )

    await vi.waitFor(() =>
      expect(downloads.names).toEqual(['bon-de-commande-1002.pdf'])
    )
    const [call] = callsTo(
      fetchMock,
      'GET /storefront/account/orders/1002/receipt'
    )
    expect(new Headers(call[1]?.headers).get('Authorization')).toBe(
      'Bearer customer-token'
    )
  })

  it('says so when the download fails', async () => {
    const user = userEvent.setup()
    captureDownloads()
    fakeApi({
      ...base,
      'GET /storefront/account/orders/1002': () => jsonResponse(order),
      'GET /storefront/account/orders/1002/receipt': () =>
        problemResponse(404, { detail: 'Commande introuvable.' }),
    })
    renderRoutes(storefrontRoutes, '/account/orders/1002')

    await user.click(
      await screen.findByRole('button', { name: 'Bon de commande (PDF)' })
    )

    expect(await screen.findByRole('alert')).toHaveTextContent(
      'Commande introuvable.'
    )
  })
})

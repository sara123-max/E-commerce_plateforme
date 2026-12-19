import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { screen, waitFor, within } from '@testing-library/react'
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
import type { ProductDetails, Variant } from '../products/products-api'
import type { StockAlert, StockMovement } from './stock-api'

const manager = [
  'products.read',
  'products.write',
  'categories.write',
  'inventory.manage',
]

function signIn(permissions = manager) {
  const session = merchantSession()
  startSession({ ...session, store: { ...session.store!, permissions } })
}

function paged<T>(items: T[]): PagedResult<T> {
  return {
    items,
    page: 1,
    pageSize: 10,
    total: items.length,
    totalPages: items.length ? 1 : 0,
  }
}

function product(overrides: Partial<ProductDetails> = {}): ProductDetails {
  return {
    id: 1,
    name: 'Chemise en lin',
    sku: 'CH-01',
    shortDescription: null,
    description: null,
    price: 89.9,
    promoPrice: null,
    costPrice: null,
    stockQuantity: 12,
    lowStockThreshold: 5,
    stockLevel: 'InStock',
    status: 'Active',
    categoryId: null,
    categoryName: null,
    variants: [],
    images: [],
    created: '2026-12-17T10:00:00Z',
    lastModified: '2026-12-17T10:00:00Z',
    ...overrides,
  }
}

const variant = (
  id: number,
  label: string,
  stockQuantity: number
): Variant => ({
  id,
  size: label,
  color: null,
  material: null,
  label,
  sku: `CH-01-${label}`,
  price: null,
  effectivePrice: 89.9,
  stockQuantity,
  stockLevel:
    stockQuantity === 0 ? 'OutOfStock' : stockQuantity <= 5 ? 'Low' : 'InStock',
})

const movement = (overrides: Partial<StockMovement>): StockMovement => ({
  id: 1,
  created: '2026-12-17T10:00:00Z',
  type: 'In',
  quantity: 12,
  stockAfter: 12,
  variantId: null,
  variantLabel: null,
  reason: 'Stock initial',
  reference: null,
  createdByName: 'Amina Ben Ali',
  ...overrides,
})

function serveProduct(details: ProductDetails, extra = {}) {
  return fakeApi({
    'GET /categories': () => jsonResponse([]),
    'GET /products/1': () => jsonResponse(details),
    'GET /products/1/stock-movements': () => jsonResponse(paged([])),
    ...extra,
  })
}

async function openMovementDialog() {
  const user = userEvent.setup()
  const [button] = await screen.findAllByRole('button', {
    name: 'Mouvement de stock',
  })
  await user.click(button)
  return { user, dialog: await screen.findByRole('dialog') }
}

beforeEach(() => resetSessionForTests({ status: 'anonymous' }))
afterEach(() => {
  vi.unstubAllGlobals()
  resetSessionForTests()
})

describe('stock movements', () => {
  it('records a restocking and shows the stock it will give', async () => {
    signIn()
    const fetchMock = serveProduct(product(), {
      'POST /products/1/stock-movements': () =>
        jsonResponse(movement({ id: 2, quantity: 20, stockAfter: 32 }), 201),
    })
    renderRoutes(routes, '/dashboard/products/1')

    const { user, dialog } = await openMovementDialog()
    await user.type(within(dialog).getByLabelText('Quantité reçue'), '20')
    expect(within(dialog).getByText('32')).toBeInTheDocument() // 12 + 20
    await user.type(
      within(dialog).getByLabelText('Référence (facultatif)'),
      'BL-2026-118'
    )
    await user.click(
      within(dialog).getByRole('button', { name: 'Enregistrer' })
    )

    await waitFor(() =>
      expect(screen.queryByRole('dialog')).not.toBeInTheDocument()
    )
    // Opening and saving the movement never saves the product form around it.
    expect(callsTo(fetchMock, 'PUT /products/1')).toHaveLength(0)
    const [, init] = callsTo(fetchMock, 'POST /products/1/stock-movements')[0]
    expect(JSON.parse(String(init?.body))).toEqual({
      type: 'In',
      quantity: 20,
      variantId: null,
      reason: null,
      reference: 'BL-2026-118',
    })
  })

  it('asks for a reason on an exit and never lets the stock go below zero', async () => {
    signIn()
    const fetchMock = serveProduct(product({ stockQuantity: 3 }))
    renderRoutes(routes, '/dashboard/products/1')

    const { user, dialog } = await openMovementDialog()
    await user.click(within(dialog).getByRole('radio', { name: 'Sortie' }))
    await user.type(within(dialog).getByLabelText('Quantité sortie'), '5')
    await user.click(
      within(dialog).getByRole('button', { name: 'Enregistrer' })
    )
    expect(
      await within(dialog).findByText(
        'Indiquez le motif (casse, perte, inventaire…).'
      )
    ).toBeInTheDocument()

    await user.type(within(dialog).getByLabelText('Motif'), 'Casse')
    await user.click(
      within(dialog).getByRole('button', { name: 'Enregistrer' })
    )
    expect(
      await within(dialog).findByText(
        'Stock insuffisant : il reste 3 unité(s).'
      )
    ).toBeInTheDocument()
    expect(callsTo(fetchMock, 'POST /products/1/stock-movements')).toHaveLength(
      0
    )
  })

  it('records a stock count on the chosen variant', async () => {
    signIn()
    const fetchMock = serveProduct(
      product({
        stockQuantity: 9,
        variants: [variant(11, 'M', 6), variant(12, 'L', 3)],
      }),
      {
        'POST /products/1/stock-movements': () =>
          jsonResponse(
            movement({ type: 'Adjustment', quantity: -1, stockAfter: 2 }),
            201
          ),
      }
    )
    renderRoutes(routes, '/dashboard/products/1')

    const { user, dialog } = await openMovementDialog()
    await user.click(within(dialog).getByRole('radio', { name: 'Inventaire' }))
    await user.type(within(dialog).getByLabelText('Stock compté'), '2')
    await user.type(
      within(dialog).getByLabelText('Motif'),
      'Inventaire mensuel'
    )
    await user.click(
      within(dialog).getByRole('button', { name: 'Enregistrer' })
    )
    expect(
      await within(dialog).findByText(
        'Choisissez la variante dont le stock change.'
      )
    ).toBeInTheDocument()

    await user.selectOptions(
      within(dialog).getByLabelText('Variante'),
      'L — 3 en stock'
    )
    await user.click(
      within(dialog).getByRole('button', { name: 'Enregistrer' })
    )

    await waitFor(() =>
      expect(
        callsTo(fetchMock, 'POST /products/1/stock-movements')
      ).toHaveLength(1)
    )
    const [, init] = callsTo(fetchMock, 'POST /products/1/stock-movements')[0]
    expect(JSON.parse(String(init?.body))).toMatchObject({
      type: 'Adjustment',
      quantity: 2,
      variantId: 12,
      reason: 'Inventaire mensuel',
    })
  })

  it('shows the server message when the stock changed meanwhile', async () => {
    signIn()
    serveProduct(product(), {
      'POST /products/1/stock-movements': () =>
        problemResponse(400, {
          detail: 'Stock insuffisant : il reste 1 unité(s).',
        }),
    })
    renderRoutes(routes, '/dashboard/products/1')

    const { user, dialog } = await openMovementDialog()
    await user.click(within(dialog).getByRole('radio', { name: 'Sortie' }))
    await user.type(within(dialog).getByLabelText('Quantité sortie'), '10')
    await user.type(within(dialog).getByLabelText('Motif'), 'Perte')
    await user.click(
      within(dialog).getByRole('button', { name: 'Enregistrer' })
    )

    expect(
      await within(dialog).findByText(
        'Stock insuffisant : il reste 1 unité(s).'
      )
    ).toBeInTheDocument()
  })

  it('shows the history and filters it by type', async () => {
    const user = userEvent.setup()
    signIn()
    const fetchMock = serveProduct(product(), {
      'GET /products/1/stock-movements': () =>
        jsonResponse(
          paged([
            movement({
              id: 2,
              type: 'Out',
              quantity: -2,
              stockAfter: 10,
              reason: 'Casse',
              reference: 'PV-7',
            }),
            movement({ id: 1 }),
          ])
        ),
    })
    renderRoutes(routes, '/dashboard/products/1')

    const exit = (await screen.findByText('Casse')).closest('tr')!
    expect(within(exit).getByText('Sortie')).toBeInTheDocument()
    expect(within(exit).getByText('−2')).toBeInTheDocument()
    expect(within(exit).getByText('Réf. PV-7')).toBeInTheDocument()
    expect(within(exit).getByText('Amina Ben Ali')).toBeInTheDocument()

    await user.selectOptions(
      screen.getByLabelText('Filtrer par type'),
      'Inventaire'
    )
    await waitFor(() => {
      const calls = callsTo(fetchMock, 'GET /products/1/stock-movements')
      const url = new URL(String(calls[calls.length - 1][0]))
      expect(url.searchParams.get('type')).toBe('Adjustment')
    })
  })

  it('shows the history without the movement button for a read-only role', async () => {
    signIn(['products.read'])
    serveProduct(product(), {
      'GET /products/1/stock-movements': () =>
        jsonResponse(paged([movement({})])),
    })
    renderRoutes(routes, '/dashboard/products/1')

    expect(await screen.findByText('Stock initial')).toBeInTheDocument()
    expect(
      screen.queryByRole('button', { name: 'Mouvement de stock' })
    ).not.toBeInTheDocument()
  })
})

describe('stock page', () => {
  const alerts: StockAlert[] = [
    {
      productId: 1,
      productName: 'Chemise en lin',
      variantId: 12,
      variantLabel: 'L',
      sku: 'CH-01-L',
      stockQuantity: 0,
      lowStockThreshold: 5,
      level: 'OutOfStock',
    },
    {
      productId: 2,
      productName: 'Robe longue',
      variantId: null,
      variantLabel: null,
      sku: 'RB-02',
      stockQuantity: 3,
      lowStockThreshold: 5,
      level: 'Low',
    },
  ]

  it('lists the alerts with their counts, filters them and restocks from the list', async () => {
    const user = userEvent.setup()
    signIn()
    const fetchMock = fakeApi({
      'GET /stock/summary': () =>
        jsonResponse({ lowCount: 1, outOfStockCount: 1 }),
      'GET /stock/alerts': () => jsonResponse(paged(alerts)),
      'GET /products/1': () =>
        jsonResponse(
          product({ variants: [variant(11, 'M', 6), variant(12, 'L', 0)] })
        ),
    })
    renderRoutes(routes, '/dashboard/stock')

    const row = (
      await screen.findByRole('link', { name: 'Chemise en lin' })
    ).closest('tr')!
    expect(within(row).getByText('Rupture')).toBeInTheDocument()
    expect(
      screen.getByRole('tab', { name: 'Toutes les alertes (2)' })
    ).toHaveAttribute('aria-selected', 'true')
    // Sidebar badge: 2 alerts.
    expect(
      within(
        screen.getByRole('navigation', { name: 'Menu principal' })
      ).getByRole('link', {
        name: /Stock.*2.*alertes/,
      })
    ).toBeInTheDocument()

    await user.click(screen.getByRole('tab', { name: 'Rupture (1)' }))
    await waitFor(() => {
      const calls = callsTo(fetchMock, 'GET /stock/alerts')
      expect(
        new URL(String(calls[calls.length - 1][0])).searchParams.get('level')
      ).toBe('OutOfStock')
    })

    await user.click(
      within(row).getByRole('button', { name: 'Réapprovisionner' })
    )
    const dialog = await screen.findByRole('dialog')
    expect(within(dialog).getByRole('radio', { name: 'Entrée' })).toBeChecked()
    expect(within(dialog).getByLabelText('Variante')).toHaveValue('12')
  })

  it('says when there is nothing to restock', async () => {
    signIn()
    fakeApi({
      'GET /stock/summary': () =>
        jsonResponse({ lowCount: 0, outOfStockCount: 0 }),
      'GET /stock/alerts': () => jsonResponse(paged([])),
    })
    renderRoutes(routes, '/dashboard/stock')

    expect(
      await screen.findByText('Aucune alerte : votre stock est suffisant.')
    ).toBeInTheDocument()
  })
})

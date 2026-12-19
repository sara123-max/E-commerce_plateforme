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
import type { Category } from '../categories/categories-api'
import type { ProductDetails, ProductListItem } from './products-api'

const writer = [
  'products.read',
  'products.write',
  'categories.write',
  'inventory.manage',
]

function signIn(permissions = writer) {
  const session = merchantSession()
  startSession({ ...session, store: { ...session.store!, permissions } })
}

const robes: Category = {
  id: 4,
  name: 'Robes',
  parentId: null,
  productCount: 1,
  childCount: 0,
}

function listItem(overrides: Partial<ProductListItem> = {}): ProductListItem {
  return {
    id: 1,
    name: 'Chemise en lin',
    sku: 'CH-01',
    categoryId: null,
    categoryName: null,
    price: 89.9,
    promoPrice: null,
    stockQuantity: 12,
    lowStockThreshold: 5,
    stockLevel: 'InStock',
    status: 'Active',
    variantCount: 0,
    thumbnailUrl: null,
    ...overrides,
  }
}

function page(
  items: ProductListItem[],
  total = items.length
): PagedResult<ProductListItem> {
  return {
    items,
    page: 1,
    pageSize: 20,
    total,
    totalPages: Math.ceil(total / 20),
  }
}

function details(overrides: Partial<ProductDetails> = {}): ProductDetails {
  return {
    id: 1,
    name: 'Chemise en lin',
    sku: 'CH-01',
    shortDescription: null,
    description: null,
    price: 89.9,
    promoPrice: null,
    costPrice: 35,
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

/** Query string of the last product list request. */
function lastListQuery(fetchMock: ReturnType<typeof fakeApi>) {
  const calls = callsTo(fetchMock, 'GET /products')
  return new URL(String(calls[calls.length - 1][0])).searchParams
}

beforeEach(() => resetSessionForTests({ status: 'anonymous' }))
afterEach(() => {
  vi.unstubAllGlobals()
  resetSessionForTests()
})

describe('product list', () => {
  it('shows each product with its price, promotion, stock and status', async () => {
    signIn()
    fakeApi({
      'GET /categories': () => jsonResponse([]),
      'GET /products': () =>
        jsonResponse(
          page([
            listItem({
              promoPrice: 69.9,
              thumbnailUrl: '/media/stores/7/products/1/a_thumb.jpg',
            }),
            listItem({
              id: 2,
              name: 'Robe longue',
              sku: 'RB-02',
              stockQuantity: 0,
              stockLevel: 'OutOfStock',
              status: 'Inactive',
              variantCount: 3,
            }),
          ])
        ),
    })
    renderRoutes(routes, '/dashboard/products')

    const first = (
      await screen.findByRole('link', { name: 'Chemise en lin' })
    ).closest('tr')!
    expect(within(first).getByText(/69,900\sDT/)).toBeInTheDocument()
    expect(within(first).getByText(/89,900\sDT/)).toHaveClass('line-through')
    expect(within(first).getByText('En stock')).toBeInTheDocument()
    expect(first.querySelector('img')).toHaveAttribute(
      'src',
      'http://api.test/media/stores/7/products/1/a_thumb.jpg'
    )

    const second = screen
      .getByRole('link', { name: 'Robe longue' })
      .closest('tr')!
    expect(within(second).getByText('RB-02 · 3 variantes')).toBeInTheDocument()
    expect(within(second).getByText('Rupture')).toBeInTheDocument()
    expect(within(second).getByText('Inactif')).toBeInTheDocument()
    expect(screen.getByText('2 produits')).toBeInTheDocument()
  })

  it('sends the search and filters to the server and goes back to page 1', async () => {
    const user = userEvent.setup()
    signIn()
    const fetchMock = fakeApi({
      'GET /categories': () => jsonResponse([robes]),
      'GET /products': () => jsonResponse(page([listItem()])),
    })
    renderRoutes(routes, '/dashboard/products?page=3')

    await screen.findByRole('link', { name: 'Chemise en lin' })
    expect(lastListQuery(fetchMock).get('page')).toBe('3')

    await user.type(
      screen.getByRole('searchbox', { name: 'Rechercher un produit' }),
      'lin'
    )
    await user.selectOptions(
      screen.getByRole('combobox', { name: 'Catégorie' }),
      'Robes'
    )
    await user.selectOptions(
      screen.getByRole('combobox', { name: 'Stock' }),
      'Stock faible'
    )
    await user.selectOptions(
      screen.getByRole('combobox', { name: 'Trier par' }),
      'Prix croissant'
    )

    await waitFor(() => {
      const query = lastListQuery(fetchMock)
      expect(Object.fromEntries(query)).toEqual({
        page: '1',
        pageSize: '20',
        search: 'lin',
        categoryId: '4',
        stock: 'Low',
        sort: 'PriceAsc',
      })
    })

    await user.click(screen.getByRole('button', { name: 'Réinitialiser' }))
    await waitFor(() =>
      expect(Object.fromEntries(lastListQuery(fetchMock))).toEqual({
        page: '1',
        pageSize: '20',
        sort: 'PriceAsc',
      })
    )
  })

  it('moves between pages', async () => {
    const user = userEvent.setup()
    signIn()
    const fetchMock = fakeApi({
      'GET /categories': () => jsonResponse([]),
      'GET /products': () => jsonResponse(page([listItem()], 45)),
    })
    renderRoutes(routes, '/dashboard/products')

    expect(
      await screen.findByText('Affichage de 1 à 20 sur 45 produits')
    ).toBeInTheDocument()
    await user.click(screen.getByRole('button', { name: 'Page 3' }))

    await waitFor(() => expect(lastListQuery(fetchMock).get('page')).toBe('3'))
  })

  it('deletes a product after confirmation', async () => {
    const user = userEvent.setup()
    signIn()
    let items = [listItem()]
    const fetchMock = fakeApi({
      'GET /categories': () => jsonResponse([]),
      'GET /products': () => jsonResponse(page(items)),
      'DELETE /products/1': () => {
        items = []
        return new Response(null, { status: 204 })
      },
    })
    renderRoutes(routes, '/dashboard/products')

    await user.click(
      await screen.findByRole('button', { name: 'Supprimer Chemise en lin' })
    )
    await user.click(
      within(await screen.findByRole('dialog')).getByRole('button', {
        name: 'Supprimer',
      })
    )

    expect(
      await screen.findByText("Aucun produit pour l'instant")
    ).toBeInTheDocument()
    expect(callsTo(fetchMock, 'DELETE /products/1')).toHaveLength(1)
  })

  it('has no create, edit or delete buttons for a read-only role', async () => {
    signIn(['products.read'])
    fakeApi({
      'GET /categories': () => jsonResponse([]),
      'GET /products': () => jsonResponse(page([listItem()])),
    })
    renderRoutes(routes, '/dashboard/products')

    await screen.findByRole('link', { name: 'Chemise en lin' })
    expect(
      screen.queryByRole('link', { name: 'Nouveau produit' })
    ).not.toBeInTheDocument()
    expect(
      screen.queryByRole('button', { name: 'Supprimer Chemise en lin' })
    ).not.toBeInTheDocument()
  })
})

describe('product form', () => {
  it('checks the fields before sending anything', async () => {
    const user = userEvent.setup()
    signIn()
    const fetchMock = fakeApi({ 'GET /categories': () => jsonResponse([]) })
    renderRoutes(routes, '/dashboard/products/new')

    await user.type(await screen.findByLabelText('Prix de vente (DT)'), '50')
    await user.type(screen.getByLabelText('Prix promotionnel (DT)'), '60')
    await user.type(screen.getByLabelText("Coût d'achat (DT)"), '12,3456')
    await user.click(screen.getByRole('button', { name: 'Créer le produit' }))

    expect(
      await screen.findByText('Le nom du produit est obligatoire.')
    ).toBeInTheDocument()
    expect(
      screen.getByText('La référence (SKU) est obligatoire.')
    ).toBeInTheDocument()
    expect(
      screen.getByText('Le prix promotionnel ne peut pas dépasser le prix.')
    ).toBeInTheDocument()
    expect(
      screen.getByText('Montant invalide (exemple : 89,900).')
    ).toBeInTheDocument()
    expect(callsTo(fetchMock, 'POST /products')).toHaveLength(0)
  })

  it('creates a product and opens its page', async () => {
    const user = userEvent.setup()
    signIn()
    const fetchMock = fakeApi({
      'GET /categories': () => jsonResponse([robes]),
      'POST /products': () =>
        jsonResponse(details({ id: 9, name: 'Robe longue' }), 201),
      'GET /products/9': () =>
        jsonResponse(details({ id: 9, name: 'Robe longue' })),
    })
    renderRoutes(routes, '/dashboard/products/new')

    await user.type(
      await screen.findByLabelText('Nom du produit'),
      'Robe longue'
    )
    await user.type(screen.getByLabelText('Référence (SKU)'), 'rb-02')
    await user.type(screen.getByLabelText('Prix de vente (DT)'), '129,9')
    await user.selectOptions(screen.getByLabelText('Catégorie'), 'Robes')
    await user.clear(screen.getByLabelText('Stock initial'))
    await user.type(screen.getByLabelText('Stock initial'), '8')
    await user.click(screen.getByRole('button', { name: 'Créer le produit' }))

    expect(
      await screen.findByRole('heading', { name: 'Robe longue' })
    ).toBeInTheDocument()
    const [, init] = callsTo(fetchMock, 'POST /products')[0]
    expect(JSON.parse(String(init?.body))).toEqual({
      name: 'Robe longue',
      sku: 'rb-02',
      shortDescription: null,
      description: null,
      price: 129.9,
      promoPrice: null,
      costPrice: null,
      lowStockThreshold: 5,
      categoryId: 4,
      status: 'Active',
      initialStock: 8,
    })
  })

  it('shows the server messages: per field, and for the whole form', async () => {
    const user = userEvent.setup()
    signIn()
    let attempt = 0
    fakeApi({
      'GET /categories': () => jsonResponse([]),
      'POST /products': () =>
        ++attempt === 1
          ? problemResponse(400, {
              errors: {
                sku: [
                  'Cette référence (SKU) est déjà utilisée dans votre boutique.',
                ],
              },
            })
          : problemResponse(400, {
              detail:
                'Votre offre permet 100 produits au maximum. Passez à une offre supérieure pour en ajouter.',
            }),
    })
    renderRoutes(routes, '/dashboard/products/new')

    await user.type(await screen.findByLabelText('Nom du produit'), 'Chemise')
    await user.type(screen.getByLabelText('Référence (SKU)'), 'CH-01')
    await user.type(screen.getByLabelText('Prix de vente (DT)'), '50')
    await user.click(screen.getByRole('button', { name: 'Créer le produit' }))
    expect(
      await screen.findByText(
        'Cette référence (SKU) est déjà utilisée dans votre boutique.'
      )
    ).toBeInTheDocument()

    await user.click(screen.getByRole('button', { name: 'Créer le produit' }))
    expect(
      await screen.findByText(/Votre offre permet 100 produits au maximum/)
    ).toBeInTheDocument()
  })

  it('loads a product, saves the changes and keeps the stock read-only', async () => {
    const user = userEvent.setup()
    signIn()
    let saved = details({ promoPrice: 69.9 })
    const fetchMock = fakeApi({
      'GET /categories': () => jsonResponse([]),
      'GET /products/1': () => jsonResponse(saved),
      'PUT /products/1': ({ body }) => {
        saved = { ...saved, name: (body as { name: string }).name }
        return jsonResponse(saved)
      },
    })
    renderRoutes(routes, '/dashboard/products/1')

    const name = await screen.findByLabelText('Nom du produit')
    expect(name).toHaveValue('Chemise en lin')
    expect(screen.getByLabelText('Prix promotionnel (DT)')).toHaveValue(
      '69,900'
    )
    expect(screen.getByLabelText("Coût d'achat (DT)")).toHaveValue('35,000')
    expect(screen.queryByLabelText('Stock initial')).not.toBeInTheDocument()
    expect(screen.getByText('Stock actuel')).toBeInTheDocument()
    expect(screen.getByRole('button', { name: 'Enregistrer' })).toBeDisabled() // nothing changed yet

    await user.clear(name)
    await user.type(name, 'Chemise en lin bio')
    await user.click(screen.getByRole('button', { name: 'Enregistrer' }))

    expect(
      await screen.findByRole('heading', { name: 'Chemise en lin bio' })
    ).toBeInTheDocument()
    const [, init] = callsTo(fetchMock, 'PUT /products/1')[0]
    const sent = JSON.parse(String(init?.body))
    expect(sent).toMatchObject({
      name: 'Chemise en lin bio',
      price: 89.9,
      promoPrice: 69.9,
      costPrice: 35,
    })
    expect(sent).not.toHaveProperty('initialStock')
  })

  it('shows the saved category of the product', async () => {
    signIn()
    fakeApi({
      'GET /categories': () => jsonResponse([robes]),
      'GET /products/1': () =>
        jsonResponse(details({ categoryId: 4, categoryName: 'Robes' })),
    })
    renderRoutes(routes, '/dashboard/products/1')

    expect(await screen.findByLabelText('Catégorie')).toHaveValue('4')
  })

  it('is read-only and hides the cost price for a role that cannot edit products', async () => {
    signIn(['products.read'])
    fakeApi({
      'GET /categories': () => jsonResponse([]),
      'GET /products/1': () => jsonResponse(details({ costPrice: null })),
    })
    renderRoutes(routes, '/dashboard/products/1')

    expect(await screen.findByLabelText('Nom du produit')).toBeDisabled()
    expect(screen.queryByLabelText("Coût d'achat (DT)")).not.toBeInTheDocument()
    expect(
      screen.queryByRole('button', { name: 'Enregistrer' })
    ).not.toBeInTheDocument()
  })

  it('says when a product does not exist (or belongs to another shop)', async () => {
    signIn()
    fakeApi({
      'GET /categories': () => jsonResponse([]),
      'GET /products/99': () =>
        problemResponse(404, { detail: 'Ce produit est introuvable.' }),
    })
    renderRoutes(routes, '/dashboard/products/99')

    expect(
      await screen.findByText('Ce produit est introuvable.')
    ).toBeInTheDocument()
    expect(
      screen.getByRole('link', { name: 'Retour aux produits' })
    ).toBeInTheDocument()
  })
})

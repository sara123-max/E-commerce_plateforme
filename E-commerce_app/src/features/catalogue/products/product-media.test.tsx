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
import type { ProductDetails, ProductImage, Variant } from './products-api'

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
    stockQuantity: 0,
    lowStockThreshold: 5,
    stockLevel: 'OutOfStock',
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

const variantM: Variant = {
  id: 11,
  size: 'M',
  color: 'Rouge',
  material: null,
  label: 'M / Rouge',
  sku: 'CH-01-M-R',
  price: null,
  effectivePrice: 89.9,
  stockQuantity: 4,
  stockLevel: 'Low',
}

function image(id: number, sortOrder: number, isPrimary = false): ProductImage {
  return {
    id,
    url: `/media/stores/7/products/1/${id}.jpg`,
    thumbnailUrl: `/media/stores/7/products/1/${id}_thumb.jpg`,
    width: 1600,
    height: 1200,
    sizeBytes: 1000,
    fileName: `photo-${id}.jpg`,
    isPrimary,
    sortOrder,
  }
}

/** Fake API around one product held in memory (the page reloads it after each change). */
function serve(initial: ProductDetails, routesOverride = {}) {
  let current = initial
  const fetchMock = fakeApi({
    'GET /categories': () => jsonResponse([]),
    'GET /products/1': () => jsonResponse(current),
    'GET /products/1/stock-movements': () =>
      jsonResponse({
        items: [],
        page: 1,
        pageSize: 10,
        total: 0,
        totalPages: 0,
      }),
    ...routesOverride,
  })
  return {
    fetchMock,
    set: (next: Partial<ProductDetails>) => {
      current = { ...current, ...next }
    },
  }
}

const jpeg = (name = 'chemise.jpg', size = 10) =>
  new File([new Uint8Array(size)], name, { type: 'image/jpeg' })

beforeEach(() => resetSessionForTests({ status: 'anonymous' }))
afterEach(() => {
  vi.unstubAllGlobals()
  resetSessionForTests()
})

describe('product variants', () => {
  it('lists the variants with their price and stock', async () => {
    signIn()
    serve(
      product({
        variants: [
          variantM,
          {
            ...variantM,
            id: 12,
            label: 'L / Rouge',
            price: 99.9,
            effectivePrice: 99.9,
          },
        ],
      })
    )
    renderRoutes(routes, '/dashboard/products/1')

    const row = (
      await screen.findByRole('cell', { name: 'M / Rouge' })
    ).closest('tr')!
    expect(within(row).getByText('prix du produit')).toBeInTheDocument()
    expect(within(row).getByText('Stock faible')).toBeInTheDocument()
    const other = screen.getByRole('cell', { name: 'L / Rouge' }).closest('tr')!
    expect(within(other).getByText(/99,900\sDT/)).toBeInTheDocument()
    expect(within(other).queryByText('prix du produit')).not.toBeInTheDocument()
  })

  it('adds a variant with its own reference, price and stock', async () => {
    const user = userEvent.setup()
    signIn()
    const api = serve(product(), {
      'POST /products/1/variants': () => {
        api.set({ variants: [variantM] })
        return jsonResponse(variantM, 201)
      },
    })
    renderRoutes(routes, '/dashboard/products/1')

    await user.click(
      await screen.findByRole('button', { name: 'Ajouter une variante' })
    )
    const dialog = await screen.findByRole('dialog')
    await user.type(within(dialog).getByLabelText('Taille'), 'M')
    await user.type(within(dialog).getByLabelText('Couleur'), 'Rouge')
    await user.type(
      within(dialog).getByLabelText('Référence (SKU)'),
      'CH-01-M-R'
    )
    await user.clear(within(dialog).getByLabelText('Stock initial'))
    await user.type(within(dialog).getByLabelText('Stock initial'), '4')
    await user.click(
      within(dialog).getByRole('button', { name: 'Ajouter la variante' })
    )

    expect(
      await screen.findByRole('cell', { name: 'M / Rouge' })
    ).toBeInTheDocument()
    const [, init] = callsTo(api.fetchMock, 'POST /products/1/variants')[0]
    expect(JSON.parse(String(init?.body))).toEqual({
      size: 'M',
      color: 'Rouge',
      material: null,
      sku: 'CH-01-M-R',
      price: null,
      initialStock: 4,
    })
  })

  it('asks for at least one option, and shows the server message for a duplicate', async () => {
    const user = userEvent.setup()
    signIn()
    const api = serve(product(), {
      'POST /products/1/variants': () =>
        problemResponse(400, {
          errors: {
            options: [
              'Une variante avec ces options existe déjà pour ce produit.',
            ],
          },
        }),
    })
    renderRoutes(routes, '/dashboard/products/1')

    await user.click(
      await screen.findByRole('button', { name: 'Ajouter une variante' })
    )
    const dialog = await screen.findByRole('dialog')
    await user.type(within(dialog).getByLabelText('Référence (SKU)'), 'CH-01-M')
    await user.click(
      within(dialog).getByRole('button', { name: 'Ajouter la variante' })
    )
    expect(
      await within(dialog).findByText(
        'Indiquez au moins une taille, une couleur ou une matière.'
      )
    ).toBeInTheDocument()
    expect(callsTo(api.fetchMock, 'POST /products/1/variants')).toHaveLength(0)

    await user.type(within(dialog).getByLabelText('Taille'), 'M')
    await user.click(
      within(dialog).getByRole('button', { name: 'Ajouter la variante' })
    )
    expect(
      await within(dialog).findByText(
        'Une variante avec ces options existe déjà pour ce produit.'
      )
    ).toBeInTheDocument()
  })

  it('does not delete a variant that still has stock', async () => {
    const user = userEvent.setup()
    signIn()
    const api = serve(product({ variants: [variantM] }))
    renderRoutes(routes, '/dashboard/products/1')

    await user.click(
      await screen.findByRole('button', {
        name: 'Supprimer la variante M / Rouge',
      })
    )

    expect(screen.queryByRole('dialog')).not.toBeInTheDocument()
    expect(
      callsTo(api.fetchMock, 'DELETE /products/1/variants/11')
    ).toHaveLength(0)
  })

  it('gives the stock the product already has to its first variant', async () => {
    const user = userEvent.setup()
    signIn()
    const api = serve(product({ stockQuantity: 7, stockLevel: 'InStock' }), {
      'POST /products/1/variants': () =>
        jsonResponse(
          { ...variantM, stockQuantity: 7, stockLevel: 'InStock' },
          201
        ),
    })
    renderRoutes(routes, '/dashboard/products/1')

    expect(
      await screen.findByText(/la première reprendra ce stock/)
    ).toBeInTheDocument()
    await user.click(
      screen.getByRole('button', { name: 'Ajouter une variante' })
    )
    const dialog = await screen.findByRole('dialog')
    expect(
      within(dialog).getByText(
        /Les 7 unité\(s\) déjà en stock seront attribuées/
      )
    ).toBeInTheDocument()
    // No initial stock here: the 7 units become the variant's stock.
    expect(
      within(dialog).queryByLabelText('Stock initial')
    ).not.toBeInTheDocument()

    await user.type(within(dialog).getByLabelText('Taille'), 'M')
    await user.type(within(dialog).getByLabelText('Référence (SKU)'), 'CH-01-M')
    await user.click(
      within(dialog).getByRole('button', { name: 'Ajouter la variante' })
    )

    await waitFor(() =>
      expect(callsTo(api.fetchMock, 'POST /products/1/variants')).toHaveLength(
        1
      )
    )
    const [, init] = callsTo(api.fetchMock, 'POST /products/1/variants')[0]
    expect(JSON.parse(String(init?.body))).toMatchObject({
      size: 'M',
      initialStock: 0,
    })
  })
})

describe('product photos', () => {
  it('uploads the chosen photos one by one and shows them', async () => {
    const user = userEvent.setup()
    signIn()
    let uploaded = 0
    const api = serve(product(), {
      'POST /products/1/images': () => {
        uploaded++
        api.set({
          images: [image(1, 0, true), ...(uploaded > 1 ? [image(2, 1)] : [])],
        })
        return jsonResponse(image(uploaded, uploaded - 1, uploaded === 1), 201)
      },
    })
    renderRoutes(routes, '/dashboard/products/1')
    await screen.findByRole('button', { name: /Ajouter des photos/ })

    await user.upload(screen.getByTestId('photo-input'), [
      jpeg('a.jpg'),
      jpeg('b.jpg'),
    ])

    expect(
      await screen.findByAltText('Photo 2 : photo-2.jpg')
    ).toBeInTheDocument()
    expect(screen.getByAltText('Photo 1 : photo-1.jpg')).toHaveAttribute(
      'src',
      'http://api.test/media/stores/7/products/1/1_thumb.jpg'
    )
    const posts = callsTo(api.fetchMock, 'POST /products/1/images')
    expect(posts).toHaveLength(2)
    const form = posts[0][1]?.body as FormData
    expect((form.get('file') as File).name).toBe('a.jpg')
    expect(screen.getByText('Principale')).toBeInTheDocument()
  })

  it('refuses other formats and files over 5 MB without sending them', async () => {
    // applyAccept: false = the test can pick a file the dialog would normally hide.
    const user = userEvent.setup({ applyAccept: false })
    signIn()
    const api = serve(product())
    renderRoutes(routes, '/dashboard/products/1')
    await screen.findByRole('button', { name: /Ajouter des photos/ })

    await user.upload(screen.getByTestId('photo-input'), [
      new File(['GIF89a'], 'anim.gif', { type: 'image/gif' }),
      jpeg('big.jpg', 5 * 1024 * 1024 + 1),
    ])

    expect(callsTo(api.fetchMock, 'POST /products/1/images')).toHaveLength(0)
  })

  it('changes the main photo, the order, and deletes a photo', async () => {
    const user = userEvent.setup()
    signIn()
    const api = serve(
      product({ images: [image(1, 0, true), image(2, 1), image(3, 2)] }),
      {
        'PUT /products/1/images/3/primary': () => jsonResponse([]),
        'PUT /products/1/images/order': () => jsonResponse([]),
        'DELETE /products/1/images/2': () =>
          new Response(null, { status: 204 }),
      }
    )
    renderRoutes(routes, '/dashboard/products/1')

    await user.click(
      await screen.findByRole('button', {
        name: 'Définir la photo 3 comme principale',
      })
    )
    await waitFor(() =>
      expect(
        callsTo(api.fetchMock, 'PUT /products/1/images/3/primary')
      ).toHaveLength(1)
    )

    await user.click(
      screen.getByRole('button', { name: 'Déplacer la photo 1 vers la droite' })
    )
    await waitFor(() => {
      const [, init] = callsTo(api.fetchMock, 'PUT /products/1/images/order')[0]
      expect(JSON.parse(String(init?.body))).toEqual({ imageIds: [2, 1, 3] })
    })

    await user.click(
      screen.getByRole('button', { name: 'Supprimer la photo 2' })
    )
    await user.click(
      within(await screen.findByRole('dialog')).getByRole('button', {
        name: 'Supprimer',
      })
    )
    await waitFor(() =>
      expect(
        callsTo(api.fetchMock, 'DELETE /products/1/images/2')
      ).toHaveLength(1)
    )
  })

  it('shows photos and variants without any action for a read-only role', async () => {
    signIn(['products.read'])
    serve(product({ images: [image(1, 0, true)], variants: [variantM] }))
    renderRoutes(routes, '/dashboard/products/1')

    expect(
      await screen.findByAltText('Photo 1 : photo-1.jpg')
    ).toBeInTheDocument()
    expect(screen.getByRole('cell', { name: 'M / Rouge' })).toBeInTheDocument()
    expect(
      screen.queryByRole('button', { name: /Ajouter des photos/ })
    ).not.toBeInTheDocument()
    expect(
      screen.queryByRole('button', { name: 'Supprimer la photo 1' })
    ).not.toBeInTheDocument()
    expect(
      screen.queryByRole('button', { name: 'Ajouter une variante' })
    ).not.toBeInTheDocument()
  })
})

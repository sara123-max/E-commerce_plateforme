import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { screen, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { renderRoutes } from '@/test/render'
import { fakeApi, jsonResponse, problemResponse } from '@/test/fake-api'
import { setCurrentShop } from './shop'
import { storefrontRoutes } from './router'
import { localCart } from './cart/local-cart'
import { resetCustomerSessionForTests } from './customer/customer-session'
import type {
  PublicProduct,
  PublicProductListItem,
  StorefrontInfo,
} from './api/types'

const shop: StorefrontInfo = {
  name: 'Fashion Store',
  subdomain: 'fashion',
  description: 'Vêtements de saison',
  logoUrl: null,
  phone: '+21698123456',
  email: 'contact@fashion.tn',
  address: 'Tunis',
  currency: 'TND',
}

function item(
  overrides: Partial<PublicProductListItem> = {}
): PublicProductListItem {
  return {
    id: 1,
    name: 'Chemise en lin',
    shortDescription: null,
    price: 89.9,
    promoPrice: null,
    categoryId: null,
    categoryName: null,
    imageUrl: null,
    inStock: true,
    hasVariants: false,
    ...overrides,
  }
}

function page(items: PublicProductListItem[]) {
  return { items, page: 1, pageSize: 12, total: items.length, totalPages: 1 }
}

const tshirt: PublicProduct = {
  id: 5,
  name: 'T-shirt',
  shortDescription: 'Coton bio',
  description: 'Un t-shirt confortable.',
  price: 30,
  promoPrice: null,
  categoryId: 2,
  categoryName: 'Hauts',
  images: [],
  variants: [
    {
      id: 51,
      label: 'M',
      size: 'M',
      color: null,
      material: null,
      price: 30,
      available: 2,
    },
    {
      id: 52,
      label: 'L',
      size: 'L',
      color: null,
      material: null,
      price: 32,
      available: 0,
    },
  ],
  available: 2,
}

beforeEach(() => {
  window.localStorage.clear()
  setCurrentShop('fashion')
  resetCustomerSessionForTests({ status: 'anonymous' })
})

afterEach(() => {
  vi.unstubAllGlobals()
  setCurrentShop(null)
})

describe('storefront', () => {
  it('shows the shop, its newest products and promotions on the home page', async () => {
    const fetchMock = fakeApi({
      'GET /storefront': () => jsonResponse(shop),
      'GET /storefront/categories': () =>
        jsonResponse([
          { id: 2, name: 'Hauts', parentId: null, productCount: 3 },
        ]),
      'GET /storefront/products': () =>
        jsonResponse(
          page([
            item(),
            item({ id: 2, name: 'Robe', price: 120, promoPrice: 90 }),
          ])
        ),
    })

    renderRoutes(storefrontRoutes, '/')

    expect(
      await screen.findByRole('heading', { level: 1, name: 'Fashion Store' })
    ).toBeInTheDocument()
    expect(screen.getAllByText('Vêtements de saison')).toHaveLength(2) // top and footer
    expect(await screen.findAllByText('Chemise en lin')).not.toHaveLength(0)
    // The category is on the page (chip) and in the footer.
    const hauts = screen.getAllByRole('link', { name: 'Hauts' })
    expect(hauts).toHaveLength(2)
    for (const link of hauts) {
      expect(link).toHaveAttribute('href', '/products?categoryId=2')
    }
    expect(screen.getAllByText('-25 %')).not.toHaveLength(0)
    expect(
      screen.getByRole('link', { name: '+21698123456' })
    ).toBeInTheDocument()

    // Every call goes to the shop's own API address: the server finds the shop from it.
    const urls = fetchMock.mock.calls.map(
      ([input]) => new URL(String(input)).host
    )
    expect(new Set(urls)).toEqual(new Set(['fashion.api.test']))
  })

  it('opens with a banner of the shop’s own photos, with a promotions slide', async () => {
    const user = userEvent.setup()
    fakeApi({
      'GET /storefront': () => jsonResponse(shop),
      'GET /storefront/categories': () => jsonResponse([]),
      'GET /storefront/products': () =>
        jsonResponse(
          page([
            item({ imageUrl: '/media/s/1-thumb.jpg' }),
            item({
              id: 2,
              name: 'Robe',
              price: 120,
              promoPrice: 90,
              imageUrl: '/media/s/2-thumb.jpg',
            }),
          ])
        ),
      'GET /storefront/products/1': () =>
        jsonResponse({
          ...tshirt,
          id: 1,
          images: [
            {
              url: '/media/s/1-large.jpg',
              thumbnailUrl: '/media/s/1-thumb.jpg',
              width: 1600,
              height: 1600,
            },
          ],
        }),
    })

    renderRoutes(storefrontRoutes, '/')

    const banner = await screen.findByRole('region', { name: 'À la une' })
    // The shop's name is the page title, in the emblem.
    expect(
      within(banner).getByRole('heading', { level: 1, name: 'Fashion Store' })
    ).toBeInTheDocument()
    expect(banner).toHaveTextContent('Bienvenue chez nous')
    expect(
      within(banner).getByRole('link', { name: /Découvrir la boutique/ })
    ).toHaveAttribute('href', '/products')
    // The full-size photo replaces the thumbnail once loaded.
    await vi.waitFor(() =>
      expect(
        banner.querySelector('img[src$="/media/s/1-large.jpg"]')
      ).not.toBeNull()
    )

    // Second slide: the promotions, with the largest discount (120 → 90 = -25 %).
    const second = within(banner).getByRole('button', {
      name: /Afficher la diapositive 2/,
    })
    await user.click(second)
    // The visible slide's dots now show the second one as current, and keep the keyboard focus.
    const current = within(banner).getByRole('button', {
      name: /Afficher la diapositive 2/,
    })
    expect(current).toHaveAttribute('aria-current', 'true')
    expect(current).toHaveFocus()
    expect(
      within(banner).getByRole('link', { name: /Voir les promotions/ })
    ).toHaveAttribute('href', '/products?onSale=true')
    expect(banner).toHaveTextContent('Promotions Jusqu’à -25 %')
  })

  it('lists the main categories in the footer, alphabetically, with an accordion on phones', async () => {
    const user = userEvent.setup()
    fakeApi({
      'GET /storefront': () => jsonResponse(shop),
      'GET /storefront/categories': () =>
        jsonResponse([
          { id: 4, name: 'Sport', parentId: null, productCount: 2 },
          { id: 2, name: 'Accessoires', parentId: null, productCount: 3 },
          { id: 9, name: 'Montres', parentId: 2, productCount: 1 },
          { id: 3, name: 'beauté', parentId: null, productCount: 1 },
        ]),
      'GET /storefront/products': () => jsonResponse(page([])),
    })

    renderRoutes(storefrontRoutes, '/')

    const nav = await screen.findByRole('navigation', {
      name: 'Catégories de la boutique',
    })
    // Main categories only, in alphabetical order (accents and case ignored).
    expect(
      within(nav)
        .getAllByRole('link')
        .map((link) => link.textContent)
    ).toEqual(['Accessoires', 'beauté', 'Sport'])
    expect(within(nav).getByRole('link', { name: 'Sport' })).toHaveAttribute(
      'href',
      '/products?categoryId=4'
    )

    const toggle = within(nav).getByRole('button', { name: 'Catégories' })
    expect(toggle).toHaveAttribute('aria-expanded', 'false')
    await user.click(toggle)
    expect(toggle).toHaveAttribute('aria-expanded', 'true')
    expect(
      document.getElementById(toggle.getAttribute('aria-controls')!)
    ).toHaveClass('block')
  })

  it('shows the categories on one scrolling line, read only once by screen readers', async () => {
    fakeApi({
      'GET /storefront': () => jsonResponse(shop),
      'GET /storefront/categories': () =>
        jsonResponse([
          { id: 2, name: 'Accessoires', parentId: null, productCount: 3 },
          { id: 3, name: 'Sport', parentId: null, productCount: 1 },
        ]),
      'GET /storefront/products': () => jsonResponse(page([])),
    })

    renderRoutes(storefrontRoutes, '/')

    const strip = await screen.findByRole('region', { name: 'Catégories' })
    // The list is repeated to fill the line and copied for the loop, but only one copy is accessible.
    expect(
      within(strip)
        .getAllByRole('link')
        .map((link) => link.textContent)
    ).toEqual(['Accessoires', 'Sport'])
    // The copies can be clicked (the moving strip often shows them under the pointer), but the Tab key skips them.
    const all = Array.from(strip.querySelectorAll('a'))
    expect(all.length).toBeGreaterThan(2)
    expect(strip.querySelector('[inert]')).toBeNull()
    expect(all.filter((a) => a.tabIndex !== -1)).toHaveLength(2)
    const track = strip.querySelector('.animate-marquee') as HTMLElement
    expect(track.style.getPropertyValue('--marquee-duration')).toBe('35s')
  })

  it.each([
    [404, 'Boutique introuvable'],
    [503, 'Boutique momentanément indisponible'],
  ])('explains a %i answer for the shop', async (status, title) => {
    fakeApi({
      'GET /storefront': () => problemResponse(status, { title: 'x' }),
    })

    renderRoutes(storefrontRoutes, '/')

    expect(
      await screen.findByRole('heading', { name: title })
    ).toBeInTheDocument()
  })

  it('sends the filters of the address to the API and changes them', async () => {
    const user = userEvent.setup()
    const fetchMock = fakeApi({
      'GET /storefront': () => jsonResponse(shop),
      'GET /storefront/categories': () =>
        jsonResponse([
          { id: 2, name: 'Hauts', parentId: null, productCount: 3 },
          { id: 3, name: 'T-shirts', parentId: 2, productCount: 1 },
        ]),
      'GET /storefront/products': () => jsonResponse(page([item()])),
    })

    renderRoutes(
      storefrontRoutes,
      '/products?search=lin&onSale=true&sort=PriceAsc'
    )

    expect(
      await screen.findByRole('heading', { name: 'Résultats pour « lin »' })
    ).toBeInTheDocument()
    const productCalls = () =>
      fetchMock.mock.calls
        .map(([input]) => new URL(String(input)))
        .filter((url) => url.pathname.endsWith('/storefront/products'))
    const first = productCalls()[0].searchParams
    expect(first.get('search')).toBe('lin')
    expect(first.get('onSale')).toBe('true')
    expect(first.get('sort')).toBe('PriceAsc')

    await user.click(await screen.findByRole('button', { name: 'T-shirts' }))

    await vi.waitFor(() =>
      expect(productCalls().at(-1)?.searchParams.get('categoryId')).toBe('3')
    )
  })

  it('needs an option, then adds it to the browser cart within the stock', async () => {
    const user = userEvent.setup()
    fakeApi({
      'GET /storefront': () => jsonResponse(shop),
      'GET /storefront/products/5': () => jsonResponse(tshirt),
    })

    renderRoutes(storefrontRoutes, '/products/5')

    const add = await screen.findByRole('button', { name: 'Ajouter au panier' })
    expect(add).toBeDisabled()
    expect(screen.getByRole('button', { name: 'L' })).toBeDisabled() // sold out

    await user.click(screen.getByRole('button', { name: 'M' }))
    expect(screen.getByText('Plus que 2 en stock')).toBeInTheDocument()
    await user.click(
      screen.getByRole('button', { name: 'Augmenter la quantité' })
    )
    expect(
      screen.getByRole('button', { name: 'Augmenter la quantité' })
    ).toBeDisabled()
    await user.click(add)

    expect(localCart.lines()).toEqual([
      { productId: 5, variantId: 51, quantity: 2 },
    ])
    const header = screen.getByRole('banner')
    expect(
      within(header).getByRole('link', { name: 'Panier, 2 article(s)' })
    ).toBeInTheDocument()

    // Already the whole stock in the cart: nothing more is added.
    await user.click(add)
    expect(localCart.lines()[0].quantity).toBe(2)
  })

  it('shows a clear page for a product that is not on sale', async () => {
    fakeApi({
      'GET /storefront': () => jsonResponse(shop),
      'GET /storefront/products/9': () =>
        problemResponse(404, { detail: 'Ce produit est introuvable.' }),
    })

    renderRoutes(storefrontRoutes, '/products/9')

    expect(
      await screen.findByRole('heading', { name: 'Produit introuvable' })
    ).toBeInTheDocument()
  })
})

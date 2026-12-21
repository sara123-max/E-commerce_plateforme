import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { renderRoutes } from '@/test/render'
import {
  callsTo,
  fakeApi,
  jsonResponse,
  problemResponse,
} from '@/test/fake-api'
import { setCurrentShop } from '../shop'
import { storefrontRoutes } from '../router'
import { resetCustomerSessionForTests } from '../customer/customer-session'
import { productIdOf, resetPageViewsForTests } from './page-views'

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

const product = {
  id: 5,
  name: 'T-shirt',
  shortDescription: null,
  description: null,
  price: 30,
  promoPrice: null,
  categoryId: null,
  categoryName: null,
  images: [],
  variants: [],
  available: 3,
}

function visitBodies(fetchMock: ReturnType<typeof fakeApi>) {
  return callsTo(fetchMock, 'POST /storefront/visits').map(
    ([, init]) =>
      JSON.parse(String(init?.body)) as {
        visitorId: string
        productId: number | null
      }
  )
}

beforeEach(() => {
  window.localStorage.clear()
  resetPageViewsForTests()
  setCurrentShop('fashion')
  resetCustomerSessionForTests({ status: 'anonymous' })
})

afterEach(() => {
  vi.unstubAllGlobals()
  setCurrentShop(null)
})

describe('storefront page views (D51)', () => {
  it('sends an anonymous page view with the product of a product page, and keeps the same visitor id', async () => {
    const fetchMock = fakeApi({
      'GET /storefront': () => jsonResponse(shop),
      'GET /storefront/categories': () => jsonResponse([]),
      'GET /storefront/products': () =>
        jsonResponse({
          items: [],
          page: 1,
          pageSize: 12,
          total: 0,
          totalPages: 0,
        }),
      'GET /storefront/products/5': () => jsonResponse(product),
      'POST /storefront/visits': () => new Response(null, { status: 204 }),
    })
    const user = userEvent.setup()
    renderRoutes(storefrontRoutes, '/products/5')

    expect(
      await screen.findByRole('heading', { name: 'T-shirt' })
    ).toBeInTheDocument()
    await vi.waitFor(() => expect(visitBodies(fetchMock)).toHaveLength(1))
    const [first] = visitBodies(fetchMock)
    expect(first.productId).toBe(5)
    expect(first.visitorId).toMatch(/^[0-9a-f-]{36}$/)
    expect(window.localStorage.getItem('tunishop_visitor_id')).toBe(
      first.visitorId
    )

    await user.click(screen.getAllByRole('link', { name: 'Fashion Store' })[0])
    await vi.waitFor(() => expect(visitBodies(fetchMock)).toHaveLength(2))
    const second = visitBodies(fetchMock)[1]
    expect(second).toEqual({ visitorId: first.visitorId, productId: null })
  })

  it('never bothers the visitor when the count fails', async () => {
    fakeApi({
      'GET /storefront': () => jsonResponse(shop),
      'GET /storefront/products/5': () => jsonResponse(product),
      'POST /storefront/visits': () =>
        problemResponse(429, { title: 'Too many' }),
    })
    renderRoutes(storefrontRoutes, '/products/5')

    expect(
      await screen.findByRole('heading', { name: 'T-shirt' })
    ).toBeInTheDocument()
    expect(screen.queryByRole('alert')).not.toBeInTheDocument()
  })

  it('reads the product of an address', () => {
    expect(productIdOf('/products/12')).toBe(12)
    expect(productIdOf('/products')).toBeNull()
    expect(productIdOf('/products/abc')).toBeNull()
    expect(productIdOf('/cart')).toBeNull()
  })
})

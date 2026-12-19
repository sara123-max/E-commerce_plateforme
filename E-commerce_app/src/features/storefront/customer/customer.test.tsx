import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { screen, waitFor, within } from '@testing-library/react'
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
import { localCart } from '../cart/local-cart'
import type { Cart } from '../cart/cart-api'
import {
  customerSessionStore,
  resetCustomerSessionForTests,
} from './customer-session'
import type { CustomerSession } from './customer-api'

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

const session: CustomerSession = {
  accessToken: 'customer-token',
  accessTokenExpiresAt: '2030-01-01T00:00:00Z',
  customer: { fullName: 'Sami Trabelsi', email: 'sami@mail.tn', phone: null },
}

const emptyCart: Cart = {
  lines: [],
  itemCount: 0,
  subtotal: 0,
  canCheckout: false,
}

function cartWith(count: number): Cart {
  return { ...emptyCart, itemCount: count }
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

describe('customer login', () => {
  it('signs in, moves the browser cart into the account and goes back to the requested page', async () => {
    const user = userEvent.setup()
    localCart.add(5, 51, 2)
    const fetchMock = fakeApi({
      'GET /storefront': () => jsonResponse(shop),
      'POST /storefront/auth/login': () => jsonResponse(session),
      'POST /storefront/cart/merge': () =>
        jsonResponse({ cart: cartWith(2), notices: [] }),
      'GET /storefront/cart': () => jsonResponse(cartWith(2)),
    })

    renderRoutes(storefrontRoutes, '/account')

    // /account needs a customer: the login page is shown.
    expect(
      await screen.findByRole('heading', { name: 'Connexion' })
    ).toBeInTheDocument()
    await user.type(
      screen.getByLabelText('E-mail ou téléphone'),
      'sami@mail.tn'
    )
    await user.type(screen.getByLabelText('Mot de passe'), 'Motdepasse1')
    await user.click(screen.getByRole('button', { name: 'Se connecter' }))

    expect(
      await screen.findByRole('heading', { name: 'Mon compte' })
    ).toBeInTheDocument()
    expect(customerSessionStore.getSnapshot().status).toBe('authenticated')

    const [, mergeInit] = callsTo(fetchMock, 'POST /storefront/cart/merge')[0]
    // Only product, option and quantity leave the browser — never a price.
    expect(JSON.parse(String(mergeInit?.body))).toEqual({
      items: [{ productId: 5, variantId: 51, quantity: 2 }],
    })
    expect(localCart.lines()).toEqual([])
    expect(
      within(screen.getByRole('banner')).getByRole('link', {
        name: 'Panier, 2 article(s)',
      })
    ).toBeInTheDocument()
  })

  it('shows the server answer for wrong credentials', async () => {
    const user = userEvent.setup()
    fakeApi({
      'GET /storefront': () => jsonResponse(shop),
      'POST /storefront/auth/login': () =>
        problemResponse(401, {
          detail: 'Identifiant ou mot de passe incorrect.',
        }),
    })

    renderRoutes(storefrontRoutes, '/login')

    await user.type(
      await screen.findByLabelText('E-mail ou téléphone'),
      'x@mail.tn'
    )
    await user.type(screen.getByLabelText('Mot de passe'), 'faux')
    await user.click(screen.getByRole('button', { name: 'Se connecter' }))

    expect(
      await screen.findByText('Identifiant ou mot de passe incorrect.')
    ).toBeInTheDocument()
    expect(customerSessionStore.getSnapshot().status).toBe('anonymous')
  })
})

describe('customer sign-up', () => {
  it('sends a code, then creates the account with it', async () => {
    const user = userEvent.setup()
    const fetchMock = fakeApi({
      'GET /storefront': () => jsonResponse(shop),
      'POST /storefront/auth/register': () =>
        jsonResponse({
          registrationId: 'reg-1',
          channel: 'Sms',
          maskedDestination: '+216*****456',
          codeExpiresAt: '2030-01-01T00:10:00Z',
          resendAvailableAt: '2030-01-01T00:01:00Z',
        }),
      'POST /storefront/auth/verify': () => jsonResponse(session),
      'GET /storefront/cart': () => jsonResponse(emptyCart),
    })

    renderRoutes(storefrontRoutes, '/register')

    await user.type(
      await screen.findByLabelText('Nom complet'),
      'Sami Trabelsi'
    )
    await user.type(screen.getByLabelText('E-mail ou téléphone'), '98 123 456')
    await user.type(screen.getByLabelText('Mot de passe'), 'Motdepasse1')
    await user.type(
      screen.getByLabelText('Confirmer le mot de passe'),
      'Motdepasse1'
    )
    await user.click(screen.getByRole('button', { name: 'Recevoir mon code' }))

    expect(
      await screen.findByText(/par SMS au \+216\*\*\*\*\*456/)
    ).toBeInTheDocument()
    const [, registerInit] = callsTo(
      fetchMock,
      'POST /storefront/auth/register'
    )[0]
    expect(JSON.parse(String(registerInit?.body))).toMatchObject({
      fullName: 'Sami Trabelsi',
      phone: '98 123 456',
    })

    await user.type(screen.getAllByRole('textbox')[0], '123456')
    await user.click(screen.getByRole('button', { name: 'Créer mon compte' }))

    expect(
      await screen.findByRole('heading', { name: 'Mon compte' })
    ).toBeInTheDocument()
    const [, verifyInit] = callsTo(fetchMock, 'POST /storefront/auth/verify')[0]
    expect(JSON.parse(String(verifyInit?.body))).toEqual({
      registrationId: 'reg-1',
      code: '123456',
    })
  })

  it('shows an email already used under the contact field', async () => {
    const user = userEvent.setup()
    fakeApi({
      'GET /storefront': () => jsonResponse(shop),
      'POST /storefront/auth/register': () =>
        problemResponse(400, {
          title: 'Validation',
          errors: {
            email: [
              'Un compte client existe déjà avec cette adresse e-mail. Connectez-vous.',
            ],
          },
        }),
    })

    renderRoutes(storefrontRoutes, '/register')

    await user.type(await screen.findByLabelText('Nom complet'), 'Sami')
    await user.type(
      screen.getByLabelText('E-mail ou téléphone'),
      'sami@mail.tn'
    )
    await user.type(screen.getByLabelText('Mot de passe'), 'Motdepasse1')
    await user.type(
      screen.getByLabelText('Confirmer le mot de passe'),
      'Motdepasse1'
    )
    await user.click(screen.getByRole('button', { name: 'Recevoir mon code' }))

    const field = screen.getByLabelText('E-mail ou téléphone')
    await waitFor(() => expect(field).toHaveAttribute('aria-invalid', 'true'))
    expect(
      screen.getByText(/existe déjà avec cette adresse/)
    ).toBeInTheDocument()
  })
})

describe('customer forgotten password', () => {
  it('asks for a code, then sets the new password', async () => {
    const user = userEvent.setup()
    const fetchMock = fakeApi({
      'GET /storefront': () => jsonResponse(shop),
      'POST /storefront/auth/forgot-password': () =>
        jsonResponse({
          channel: 'Email',
          message: 'Si un compte client correspond…',
        }),
      'POST /storefront/auth/reset-password': () =>
        new Response(null, { status: 204 }),
    })

    renderRoutes(storefrontRoutes, '/forgot-password')

    await user.type(
      await screen.findByLabelText('E-mail ou téléphone'),
      'sami@mail.tn'
    )
    await user.click(screen.getByRole('button', { name: 'Recevoir un code' }))

    expect(
      await screen.findByText('Si un compte client correspond…')
    ).toBeInTheDocument()
    await user.type(screen.getAllByRole('textbox')[0], '654321')
    await user.type(screen.getByLabelText('Nouveau mot de passe'), 'Nouveau123')
    await user.type(
      screen.getByLabelText('Confirmer le mot de passe'),
      'Nouveau123'
    )
    await user.click(
      screen.getByRole('button', { name: 'Changer mon mot de passe' })
    )

    expect(
      await screen.findByRole('heading', { name: 'Connexion' })
    ).toBeInTheDocument()
    const [, init] = callsTo(
      fetchMock,
      'POST /storefront/auth/reset-password'
    )[0]
    expect(JSON.parse(String(init?.body))).toEqual({
      identifier: 'sami@mail.tn',
      code: '654321',
      newPassword: 'Nouveau123',
      confirmPassword: 'Nouveau123',
    })
  })
})

describe('signed-in customer', () => {
  it('adds to the server cart and signs out', async () => {
    const user = userEvent.setup()
    resetCustomerSessionForTests({ status: 'authenticated', session })
    const fetchMock = fakeApi({
      'GET /storefront': () => jsonResponse(shop),
      'GET /storefront/cart': () => jsonResponse(emptyCart),
      'GET /storefront/products/7': () =>
        jsonResponse({
          id: 7,
          name: 'Robe',
          shortDescription: null,
          description: null,
          price: 120,
          promoPrice: null,
          categoryId: null,
          categoryName: null,
          images: [],
          variants: [],
          available: 4,
        }),
      'POST /storefront/cart/items': () => jsonResponse(cartWith(1)),
      'POST /storefront/auth/logout': () => new Response(null, { status: 204 }),
    })

    renderRoutes(storefrontRoutes, '/products/7')

    await user.click(
      await screen.findByRole('button', { name: 'Ajouter au panier' })
    )

    const [, addInit] = callsTo(fetchMock, 'POST /storefront/cart/items')[0]
    expect(JSON.parse(String(addInit?.body))).toEqual({
      productId: 7,
      variantId: null,
      quantity: 1,
    })
    expect((addInit?.headers as Headers).get('Authorization')).toBe(
      'Bearer customer-token'
    )
    expect(localCart.lines()).toEqual([]) // nothing in the browser once signed in
    expect(
      await within(screen.getByRole('banner')).findByRole('link', {
        name: 'Panier, 1 article(s)',
      })
    ).toBeInTheDocument()

    await user.click(
      within(screen.getByRole('banner')).getByRole('link', {
        name: 'Mon compte',
      })
    )
    await user.click(
      await screen.findByRole('button', { name: 'Se déconnecter' })
    )

    expect(callsTo(fetchMock, 'POST /storefront/auth/logout')).toHaveLength(1)
    expect(customerSessionStore.getSnapshot().status).toBe('anonymous')
  })
})

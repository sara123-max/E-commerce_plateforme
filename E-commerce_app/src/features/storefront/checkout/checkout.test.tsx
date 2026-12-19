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
import { viewOfLocalLine } from '../cart/use-cart-view'
import type { Cart } from '../cart/cart-api'
import type { PublicProduct } from '../api/types'
import { resetCustomerSessionForTests } from '../customer/customer-session'
import type { CustomerAddress } from '../customer/addresses-api'
import type { CustomerOrder } from '../orders/orders-api'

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
    customer: { fullName: 'Sami Trabelsi', email: 'sami@mail.tn', phone: null },
  },
}

function product(overrides: Partial<PublicProduct> = {}): PublicProduct {
  return {
    id: 1,
    name: 'Chemise',
    shortDescription: null,
    description: null,
    price: 50,
    promoPrice: null,
    categoryId: null,
    categoryName: null,
    images: [],
    variants: [],
    available: 3,
    ...overrides,
  }
}

const cart: Cart = {
  lines: [
    {
      id: 10,
      productId: 1,
      variantId: null,
      name: 'Chemise',
      variantLabel: null,
      imageUrl: null,
      unitPrice: 50,
      quantity: 2,
      available: 3,
      lineTotal: 100,
      problem: null,
    },
  ],
  itemCount: 2,
  subtotal: 100,
  canCheckout: true,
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

const deliveryMethods = [
  {
    id: 3,
    name: 'Standard',
    description: null,
    type: 'HomeDelivery',
    fee: 7,
    freeShippingThreshold: null,
    governorates: ['Tunis', 'Ariana'],
    estimatedDelay: '2 à 4 jours',
  },
  {
    id: 4,
    name: 'Express',
    description: null,
    type: 'Express',
    fee: 12,
    freeShippingThreshold: null,
    governorates: ['Tunis'],
    estimatedDelay: '1 jour',
  },
]

const placedOrder: CustomerOrder = {
  number: 1001,
  reference: '#1001',
  placedAt: '2026-12-18T10:00:00Z',
  status: 'Pending',
  paymentMethod: 'CashOnDelivery',
  paymentStatus: 'Pending',
  items: [],
  subtotal: 100,
  discount: 0,
  deliveryFee: 7,
  total: 107,
  deliveryMethodName: 'Standard',
  deliveryEstimatedDelay: '2 à 4 jours',
  shippingAddress: { ...home },
  note: null,
  history: [{ status: 'Pending', changedAt: '2026-12-18T10:00:00Z' }],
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

const bienvenue = {
  code: 'BIENVENUE',
  type: 'Percentage' as const,
  value: 10,
  subtotal: 100,
  discount: 10,
}

function placed(total: number) {
  return {
    number: 1001,
    reference: '#1001',
    status: 'Pending',
    paymentMethod: 'CashOnDelivery',
    total,
    placedAt: '2026-12-18T10:00:00Z',
  }
}

describe('viewOfLocalLine', () => {
  it('uses the server price and flags what cannot be ordered', () => {
    const p = product({
      promoPrice: 40,
      variants: [
        {
          id: 11,
          label: 'M',
          size: 'M',
          color: null,
          material: null,
          price: 45,
          available: 1,
        },
      ],
      available: 1,
    })

    expect(
      viewOfLocalLine({ productId: 1, variantId: 11, quantity: 1 }, p)
    ).toMatchObject({
      unitPrice: 45,
      variantLabel: 'M',
      problem: null,
    })
    expect(
      viewOfLocalLine({ productId: 1, variantId: 11, quantity: 2 }, p).problem
    ).toBe('Il ne reste que 1 unité(s) en stock.')
    expect(
      viewOfLocalLine({ productId: 1, variantId: null, quantity: 1 }, p).problem
    ).toBe('Choisissez une option pour ce produit.')
    expect(
      viewOfLocalLine({ productId: 1, variantId: 99, quantity: 1 }, p).problem
    ).toBe('Cette option n’est plus disponible.')
    expect(
      viewOfLocalLine({ productId: 1, variantId: null, quantity: 1 }, null)
        .problem
    ).toBe('Ce produit n’est plus disponible.')
  })
})

describe('cart page', () => {
  it('shows the browser cart with server prices and asks a visitor to log in to order', async () => {
    const user = userEvent.setup()
    localCart.add(1, null, 2)
    localCart.add(2, null, 5)
    fakeApi({
      'GET /storefront': () => jsonResponse(shop),
      'GET /storefront/products/1': () =>
        jsonResponse(product({ promoPrice: 40 })),
      'GET /storefront/products/2': () =>
        jsonResponse(
          product({ id: 2, name: 'Robe', price: 120, available: 2 })
        ),
    })

    renderRoutes(storefrontRoutes, '/cart')

    const lines = await screen.findByRole('list', {
      name: 'Articles du panier',
    })
    expect(
      within(lines).getByText('Il ne reste que 2 unité(s) en stock.')
    ).toBeInTheDocument()
    // The summary button and the phone's bottom bar both stay off while a line has a problem.
    const orderButtons = screen.getAllByRole('button', { name: 'Commander' })
    expect(orderButtons).toHaveLength(2)
    orderButtons.forEach((button) => expect(button).toBeDisabled())

    await user.click(
      screen.getByRole('button', { name: 'Retirer Robe du panier' })
    )

    expect(localCart.lines()).toEqual([
      { productId: 1, variantId: null, quantity: 2 },
    ])
    const summary = screen.getByRole('region', { name: 'Récapitulatif' })
    expect(within(summary).getAllByText('80,000 DT')).toHaveLength(2) // 2 × 40 (promotion)

    await user.click(screen.getAllByRole('button', { name: 'Commander' })[0])
    expect(
      await screen.findByRole('heading', { name: 'Connexion' })
    ).toBeInTheDocument()
  })

  it('changes and removes lines of the signed-in customer’s cart on the server', async () => {
    const user = userEvent.setup()
    resetCustomerSessionForTests(signedIn)
    const fetchMock = fakeApi({
      'GET /storefront': () => jsonResponse(shop),
      'GET /storefront/cart': () => jsonResponse(cart),
      'PUT /storefront/cart/items/10': () =>
        jsonResponse({
          ...cart,
          lines: [{ ...cart.lines[0], quantity: 3, lineTotal: 150 }],
          itemCount: 3,
          subtotal: 150,
        }),
      'DELETE /storefront/cart/items/10': () =>
        jsonResponse({
          lines: [],
          itemCount: 0,
          subtotal: 0,
          canCheckout: false,
        }),
    })

    renderRoutes(storefrontRoutes, '/cart')

    await user.click(
      await screen.findByRole('button', { name: 'Augmenter la quantité' })
    )
    await waitFor(() =>
      expect(callsTo(fetchMock, 'PUT /storefront/cart/items/10')).toHaveLength(
        1
      )
    )
    expect(
      JSON.parse(
        String(callsTo(fetchMock, 'PUT /storefront/cart/items/10')[0][1]?.body)
      )
    ).toEqual({ quantity: 3 })
    expect(await screen.findAllByText('150,000 DT')).not.toHaveLength(0)

    await user.click(
      screen.getByRole('button', { name: 'Retirer Chemise du panier' })
    )
    expect(
      await screen.findByText('Votre panier est vide.')
    ).toBeInTheDocument()
  })
})

describe('checkout', () => {
  it('places a cash-on-delivery order once and shows its number', async () => {
    const user = userEvent.setup()
    resetCustomerSessionForTests(signedIn)
    const fetchMock = fakeApi({
      'GET /storefront': () => jsonResponse(shop),
      'GET /storefront/cart': () => jsonResponse(cart),
      'GET /storefront/account/addresses': () => jsonResponse([home]),
      'GET /storefront/delivery-methods': () => jsonResponse(deliveryMethods),
      'POST /storefront/checkout': () =>
        jsonResponse({
          number: 1001,
          reference: '#1001',
          status: 'Pending',
          paymentMethod: 'CashOnDelivery',
          total: 112,
          placedAt: '2026-12-18T10:00:00Z',
        }),
      'GET /storefront/account/orders/1001': () =>
        jsonResponse({ ...placedOrder, total: 112 }),
    })

    renderRoutes(storefrontRoutes, '/checkout')

    // Defaults: the default address and the first delivery method.
    expect(
      await screen.findByRole('radio', { name: /Sami Trabelsi/ })
    ).toBeChecked()
    expect(screen.getByRole('radio', { name: /Standard/ })).toBeChecked()
    expect(screen.getByText('Paiement à la livraison')).toBeInTheDocument()

    await user.click(screen.getByRole('radio', { name: /Express/ }))
    await user.type(
      screen.getByLabelText(/Message pour la boutique/),
      'Sonnez deux fois'
    )
    await user.click(
      screen.getByRole('button', { name: /Confirmer la commande · 112,000 DT/ })
    )

    expect(
      await screen.findByRole('heading', {
        name: 'Merci pour votre commande !',
      })
    ).toBeInTheDocument()
    expect(screen.getByText('#1001')).toBeInTheDocument()

    const [, init] = callsTo(fetchMock, 'POST /storefront/checkout')[0]
    const body = JSON.parse(String(init?.body))
    expect(body).toMatchObject({
      addressId: 7,
      deliveryMethodId: 4,
      note: 'Sonnez deux fois',
    })
    expect(body.idempotencyKey).toMatch(/^[0-9a-f-]{36}$/)
    // Prices are never sent: the server computes them.
    expect(body).not.toHaveProperty('total')
  })

  it('keeps the same checkout key when the customer tries again after an error', async () => {
    const user = userEvent.setup()
    resetCustomerSessionForTests(signedIn)
    const fetchMock = fakeApi({
      'GET /storefront': () => jsonResponse(shop),
      'GET /storefront/cart': () => jsonResponse(cart),
      'GET /storefront/account/addresses': () => jsonResponse([home]),
      'GET /storefront/delivery-methods': () => jsonResponse(deliveryMethods),
      'POST /storefront/checkout': () =>
        problemResponse(400, {
          detail: 'Votre panier a changé : vérifiez votre panier.',
        }),
    })

    renderRoutes(storefrontRoutes, '/checkout')

    const confirm = await screen.findByRole('button', {
      name: /Confirmer la commande/,
    })
    await user.click(confirm)
    expect(
      await screen.findAllByText(
        'Votre panier a changé : vérifiez votre panier.'
      )
    ).not.toHaveLength(0)
    await user.click(
      screen.getByRole('button', { name: /Confirmer la commande/ })
    )

    await waitFor(() =>
      expect(callsTo(fetchMock, 'POST /storefront/checkout')).toHaveLength(2)
    )
    const keys = callsTo(fetchMock, 'POST /storefront/checkout').map(
      ([, init]) => JSON.parse(String(init?.body)).idempotencyKey
    )
    expect(keys[0]).toBe(keys[1])
  })

  it('offers only the methods that deliver to the chosen address', async () => {
    const user = userEvent.setup()
    resetCustomerSessionForTests(signedIn)
    const sousse: CustomerAddress = {
      ...home,
      id: 8,
      label: 'Famille',
      city: 'Sousse',
      governorate: 'Sousse',
      isDefault: false,
    }
    fakeApi({
      'GET /storefront': () => jsonResponse(shop),
      'GET /storefront/cart': () => jsonResponse(cart),
      'GET /storefront/account/addresses': () => jsonResponse([home, sousse]),
      'GET /storefront/delivery-methods': () =>
        jsonResponse([
          ...deliveryMethods,
          {
            ...deliveryMethods[0],
            id: 5,
            name: 'Sahel',
            governorates: ['Sousse', 'Monastir'],
          },
        ]),
    })

    renderRoutes(storefrontRoutes, '/checkout')

    // Tunis: Standard and Express, not Sahel.
    expect(await screen.findByRole('radio', { name: /Standard/ })).toBeChecked()
    expect(screen.getByRole('radio', { name: /Express/ })).toBeInTheDocument()
    expect(
      screen.queryByRole('radio', { name: /Sahel/ })
    ).not.toBeInTheDocument()

    await user.click(screen.getByRole('radio', { name: /Famille/ }))

    // Sousse: only Sahel, chosen automatically.
    expect(screen.getByRole('radio', { name: /Sahel/ })).toBeChecked()
    expect(
      screen.queryByRole('radio', { name: /Standard/ })
    ).not.toBeInTheDocument()
  })

  it('tells the customer when no method delivers to the address', async () => {
    resetCustomerSessionForTests(signedIn)
    fakeApi({
      'GET /storefront': () => jsonResponse(shop),
      'GET /storefront/cart': () => jsonResponse(cart),
      'GET /storefront/account/addresses': () =>
        jsonResponse([{ ...home, governorate: 'Tozeur', city: 'Tozeur' }]),
      'GET /storefront/delivery-methods': () => jsonResponse(deliveryMethods),
    })

    renderRoutes(storefrontRoutes, '/checkout')

    expect(
      await screen.findByText(
        /Aucun mode de livraison ne dessert le gouvernorat de Tozeur/
      )
    ).toBeInTheDocument()
    expect(
      screen.getByRole('button', { name: /Confirmer la commande/ })
    ).toBeDisabled()
  })

  it('shows free delivery from the method’s threshold', async () => {
    resetCustomerSessionForTests(signedIn)
    fakeApi({
      'GET /storefront': () => jsonResponse(shop),
      'GET /storefront/cart': () => jsonResponse(cart),
      'GET /storefront/account/addresses': () => jsonResponse([home]),
      'GET /storefront/delivery-methods': () =>
        jsonResponse([
          { ...deliveryMethods[0], freeShippingThreshold: cart.subtotal },
          { ...deliveryMethods[1], freeShippingThreshold: cart.subtotal + 1 },
        ]),
    })

    renderRoutes(storefrontRoutes, '/checkout')

    const standard = await screen.findByRole('radio', { name: /Standard/ })
    expect(standard.closest('label')).toHaveTextContent('Gratuite')
    const express = screen.getByRole('radio', { name: /Express/ })
    expect(express.closest('label')).toHaveTextContent('12,000 DT')
    expect(express.closest('label')).toHaveTextContent('Gratuite dès')
    expect(
      screen.getByRole('button', {
        name: new RegExp(`Confirmer la commande · ${cart.subtotal}`),
      })
    ).toBeInTheDocument()
  })

  it('applies a promo code, decides free delivery after the discount and sends the code', async () => {
    const user = userEvent.setup()
    resetCustomerSessionForTests(signedIn)
    const fetchMock = fakeApi({
      'GET /storefront': () => jsonResponse(shop),
      'GET /storefront/cart': () => jsonResponse(cart),
      'GET /storefront/account/addresses': () => jsonResponse([home]),
      'GET /storefront/delivery-methods': () =>
        jsonResponse([
          { ...deliveryMethods[0], freeShippingThreshold: cart.subtotal },
        ]),
      'POST /storefront/checkout/coupon': () =>
        jsonResponse({
          code: 'ETE2026',
          type: 'Percentage',
          value: 15,
          subtotal: 100,
          discount: 15,
        }),
      'POST /storefront/checkout': () =>
        jsonResponse({
          number: 1001,
          reference: '#1001',
          status: 'Pending',
          paymentMethod: 'CashOnDelivery',
          total: 92,
          placedAt: '2026-12-18T10:00:00Z',
        }),
      'GET /storefront/account/orders/1001': () =>
        jsonResponse({ ...placedOrder, discount: 15, total: 92 }),
    })

    renderRoutes(storefrontRoutes, '/checkout')

    // 100 DT: free delivery before the code.
    expect(
      await screen.findByRole('button', {
        name: /Confirmer la commande · 100,000 DT/,
      })
    ).toBeInTheDocument()

    await user.type(screen.getByLabelText('Code promo'), 'ete2026')
    await user.click(screen.getByRole('button', { name: 'Appliquer' }))

    expect(await screen.findByText('Réduction (ETE2026)')).toBeInTheDocument()
    expect(screen.getByText('−15,000 DT')).toBeInTheDocument()
    // 85 DT left: below the 100 DT threshold, so the 7 DT fee comes back.
    await user.click(
      screen.getByRole('button', { name: /Confirmer la commande · 92,000 DT/ })
    )

    expect(
      await screen.findByRole('heading', {
        name: 'Merci pour votre commande !',
      })
    ).toBeInTheDocument()
    const [, checkInit] = callsTo(
      fetchMock,
      'POST /storefront/checkout/coupon'
    )[0]
    expect(JSON.parse(String(checkInit?.body))).toEqual({ code: 'ete2026' })
    const [, init] = callsTo(fetchMock, 'POST /storefront/checkout')[0]
    expect(JSON.parse(String(init?.body))).toMatchObject({
      couponCode: 'ETE2026',
    })
  })

  it('says why a promo code cannot be used and lets the customer remove one', async () => {
    const user = userEvent.setup()
    resetCustomerSessionForTests(signedIn)
    let answer: 'expired' | 'ok' = 'expired'
    fakeApi({
      'GET /storefront': () => jsonResponse(shop),
      'GET /storefront/cart': () => jsonResponse(cart),
      'GET /storefront/account/addresses': () => jsonResponse([home]),
      'GET /storefront/delivery-methods': () => jsonResponse(deliveryMethods),
      'POST /storefront/checkout/coupon': () =>
        answer === 'expired'
          ? problemResponse(400, {
              errors: { couponCode: ['Ce code promo a expiré.'] },
            })
          : jsonResponse({
              code: 'MOINS20',
              type: 'FixedAmount',
              value: 20,
              subtotal: 100,
              discount: 20,
            }),
    })

    renderRoutes(storefrontRoutes, '/checkout')

    await user.type(await screen.findByLabelText('Code promo'), 'PASSE')
    await user.click(screen.getByRole('button', { name: 'Appliquer' }))
    expect(
      await screen.findByText('Ce code promo a expiré.')
    ).toBeInTheDocument()
    expect(screen.getByLabelText('Code promo')).toHaveAttribute(
      'aria-invalid',
      'true'
    )

    answer = 'ok'
    await user.clear(screen.getByLabelText('Code promo'))
    await user.type(screen.getByLabelText('Code promo'), 'moins20')
    await user.click(screen.getByRole('button', { name: 'Appliquer' }))
    expect(
      await screen.findByRole('button', {
        name: /Confirmer la commande · 87,000 DT/,
      })
    ).toBeInTheDocument()

    await user.click(
      screen.getByRole('button', { name: 'Retirer le code MOINS20' })
    )
    expect(screen.queryByText('Réduction (MOINS20)')).not.toBeInTheDocument()
    expect(
      screen.getByRole('button', { name: /Confirmer la commande · 107,000 DT/ })
    ).toBeInTheDocument()
  })

  it('offers to apply a promo code typed but not applied, with the new total', async () => {
    const user = userEvent.setup()
    resetCustomerSessionForTests(signedIn)
    let valid = false
    const fetchMock = fakeApi({
      'GET /storefront': () => jsonResponse(shop),
      'GET /storefront/cart': () => jsonResponse(cart),
      'GET /storefront/account/addresses': () => jsonResponse([home]),
      'GET /storefront/delivery-methods': () => jsonResponse(deliveryMethods),
      'POST /storefront/checkout/coupon': () =>
        valid
          ? jsonResponse(bienvenue)
          : problemResponse(400, {
              errors: { couponCode: ["Ce code promo n'existe pas."] },
            }),
      'POST /storefront/checkout': () => jsonResponse(placed(97)),
      'GET /storefront/account/orders/1001': () =>
        jsonResponse({ ...placedOrder, discount: 10, total: 97 }),
    })

    renderRoutes(storefrontRoutes, '/checkout')

    // A wrong code, "Appliquer" forgotten: nothing is placed, the field says why.
    await user.type(await screen.findByLabelText('Code promo'), 'BIENVENU')
    await user.click(
      screen.getByRole('button', { name: /Confirmer la commande/ })
    )
    expect(
      await screen.findByText("Ce code promo n'existe pas.")
    ).toBeInTheDocument()
    expect(screen.getByLabelText('Code promo')).toHaveFocus()
    expect(screen.queryByRole('dialog')).not.toBeInTheDocument()

    // Corrected, still not applied: the dialog shows the discount and the new total.
    valid = true
    await user.type(screen.getByLabelText('Code promo'), 'e')
    await user.click(
      screen.getByRole('button', { name: /Confirmer la commande/ })
    )
    const dialog = await screen.findByRole('dialog', {
      name: 'Appliquer le code BIENVENUE ?',
    })
    expect(within(dialog).getByText('−10,000 DT')).toBeInTheDocument()

    // Closing it places nothing.
    await user.keyboard('{Escape}')
    expect(screen.queryByRole('dialog')).not.toBeInTheDocument()
    expect(callsTo(fetchMock, 'POST /storefront/checkout')).toHaveLength(0)

    await user.click(
      screen.getByRole('button', { name: /Confirmer la commande/ })
    )
    await user.click(
      within(
        await screen.findByRole('dialog', {
          name: 'Appliquer le code BIENVENUE ?',
        })
      ).getByRole('button', {
        name: 'Appliquer et commander · 97,000 DT',
      })
    )
    expect(
      await screen.findByRole('heading', {
        name: 'Merci pour votre commande !',
      })
    ).toBeInTheDocument()
    const calls = callsTo(fetchMock, 'POST /storefront/checkout')
    expect(calls).toHaveLength(1)
    expect(JSON.parse(String(calls[0][1]?.body))).toMatchObject({
      couponCode: 'BIENVENUE',
    })
  })

  it('orders without the typed code when the customer says so', async () => {
    const user = userEvent.setup()
    resetCustomerSessionForTests(signedIn)
    const fetchMock = fakeApi({
      'GET /storefront': () => jsonResponse(shop),
      'GET /storefront/cart': () => jsonResponse(cart),
      'GET /storefront/account/addresses': () => jsonResponse([home]),
      'GET /storefront/delivery-methods': () => jsonResponse(deliveryMethods),
      'POST /storefront/checkout/coupon': () => jsonResponse(bienvenue),
      'POST /storefront/checkout': () => jsonResponse(placed(107)),
      'GET /storefront/account/orders/1001': () => jsonResponse(placedOrder),
    })

    renderRoutes(storefrontRoutes, '/checkout')

    await user.type(await screen.findByLabelText('Code promo'), 'bienvenue')
    await user.click(
      screen.getByRole('button', { name: /Confirmer la commande/ })
    )
    await user.click(
      within(await screen.findByRole('dialog')).getByRole('button', {
        name: 'Commander sans le code',
      })
    )

    expect(
      await screen.findByRole('heading', {
        name: 'Merci pour votre commande !',
      })
    ).toBeInTheDocument()
    const [, init] = callsTo(fetchMock, 'POST /storefront/checkout')[0]
    expect(JSON.parse(String(init?.body))).toMatchObject({ couponCode: null })
  })

  it('asks for a first address before ordering', async () => {
    const user = userEvent.setup()
    resetCustomerSessionForTests(signedIn)
    let addresses: CustomerAddress[] = []
    const fetchMock = fakeApi({
      'GET /storefront': () => jsonResponse(shop),
      'GET /storefront/cart': () => jsonResponse(cart),
      'GET /storefront/account/addresses': () => jsonResponse(addresses),
      'GET /storefront/delivery-methods': () => jsonResponse(deliveryMethods),
      'GET /storefront/governorates': () => jsonResponse(['Ariana', 'Tunis']),
      'POST /storefront/account/addresses': () => {
        addresses = [home]
        return jsonResponse(home, 201)
      },
    })

    renderRoutes(storefrontRoutes, '/checkout')

    expect(
      await screen.findByRole('button', { name: /Confirmer la commande/ })
    ).toBeDisabled()
    expect(screen.getByLabelText('Nom du destinataire')).toHaveValue(
      'Sami Trabelsi'
    )
    await user.type(screen.getByLabelText('Téléphone'), '98123456')
    await user.type(screen.getByLabelText('Adresse'), '12 rue de Marseille')
    await user.type(screen.getByLabelText('Ville'), 'Tunis')
    await user.selectOptions(
      await screen.findByLabelText('Gouvernorat'),
      'Tunis'
    )
    await user.click(
      screen.getByRole('button', { name: 'Enregistrer l’adresse' })
    )

    expect(
      await screen.findByRole('radio', { name: /Sami Trabelsi/ })
    ).toBeChecked()
    expect(
      screen.getByRole('button', { name: /Confirmer la commande/ })
    ).toBeEnabled()
    expect(
      JSON.parse(
        String(
          callsTo(fetchMock, 'POST /storefront/account/addresses')[0][1]?.body
        )
      )
    ).toMatchObject({
      phone: '98123456',
      governorate: 'Tunis',
      postalCode: null,
      label: null,
    })
  })
})

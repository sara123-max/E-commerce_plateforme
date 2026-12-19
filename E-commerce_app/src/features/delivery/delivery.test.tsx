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
import { GOVERNORATES } from '@/lib/governorates'
import type { DeliveryMethod } from './delivery-api'

function signIn(permissions = ['products.read', 'delivery.manage']) {
  const session = merchantSession()
  startSession({ ...session, store: { ...session.store!, permissions } })
}

const grandTunis = ['Ariana', 'Ben Arous', 'La Manouba', 'Tunis']

const standard: DeliveryMethod = {
  id: 1,
  name: 'Standard',
  description: 'Partout en Tunisie',
  type: 'HomeDelivery',
  carrier: 'Aramex',
  fee: 7,
  freeShippingThreshold: 150,
  governorates: [...GOVERNORATES],
  minDays: 2,
  maxDays: 4,
  estimatedDelay: '2 à 4 jours',
  isActive: true,
  sortOrder: 0,
}
const pickup: DeliveryMethod = {
  id: 2,
  name: 'Retrait en boutique',
  description: null,
  type: 'StorePickup',
  carrier: 'Mon propre service de livraison',
  fee: 0,
  freeShippingThreshold: null,
  governorates: grandTunis,
  minDays: null,
  maxDays: null,
  estimatedDelay: null,
  isActive: false,
  sortOrder: 1,
}

beforeEach(() => resetSessionForTests({ status: 'anonymous' }))
afterEach(() => {
  vi.unstubAllGlobals()
  resetSessionForTests()
})

describe('delivery methods list', () => {
  it('lists the methods with their type, fee, zones, delay and status', async () => {
    signIn()
    fakeApi({
      'GET /delivery-methods': () => jsonResponse([standard, pickup]),
    })
    renderRoutes(routes, '/dashboard/delivery')

    const rows = await screen.findAllByRole('row')
    expect(rows).toHaveLength(3)
    expect(rows[1]).toHaveTextContent('Standard')
    expect(rows[1]).toHaveTextContent('À domicile · Aramex')
    expect(rows[1]).toHaveTextContent('7,000 DT')
    expect(rows[1]).toHaveTextContent('Gratuite dès 150,000 DT')
    expect(rows[1]).toHaveTextContent('Toute la Tunisie')
    expect(rows[1]).toHaveTextContent('2 à 4 jours')
    expect(rows[1]).toHaveTextContent('Proposé')
    expect(rows[2]).toHaveTextContent('Retrait en magasin')
    expect(rows[2]).toHaveTextContent('Gratuite')
    expect(rows[2]).toHaveTextContent('Grand Tunis')
    expect(rows[2]).toHaveTextContent('Masqué')
    expect(
      screen.getByText('2 modes de livraison · 1 proposé aux clients')
    ).toBeInTheDocument()
    expect(screen.queryByRole('alert')).not.toBeInTheDocument()
  })

  it('warns that customers cannot order while no method is offered', async () => {
    signIn()
    fakeApi({ 'GET /delivery-methods': () => jsonResponse([pickup]) })
    renderRoutes(routes, '/dashboard/delivery')

    expect(await screen.findByRole('alert')).toHaveTextContent(
      'Vos clients ne peuvent pas encore commander.'
    )
  })

  it('hides a method from customers in one click, keeping its other values', async () => {
    const user = userEvent.setup()
    signIn()
    const fetchMock = fakeApi({
      'GET /delivery-methods': () => jsonResponse([standard]),
      'PUT /delivery-methods/1': ({ body }) =>
        jsonResponse({ ...(body as DeliveryMethod), id: 1 }),
    })
    renderRoutes(routes, '/dashboard/delivery')

    await user.click(
      await screen.findByRole('button', { name: 'Masquer Standard' })
    )

    await vi.waitFor(() =>
      expect(callsTo(fetchMock, 'PUT /delivery-methods/1')).toHaveLength(1)
    )
    const [, init] = callsTo(fetchMock, 'PUT /delivery-methods/1')[0]
    expect(JSON.parse(String(init?.body))).toEqual({
      name: 'Standard',
      description: 'Partout en Tunisie',
      type: 'HomeDelivery',
      carrier: 'Aramex',
      fee: 7,
      freeShippingThreshold: 150,
      governorates: [...GOVERNORATES],
      minDays: 2,
      maxDays: 4,
      isActive: false,
      sortOrder: 0,
    })
  })

  it('deletes a method after confirmation', async () => {
    const user = userEvent.setup()
    signIn()
    let list = [standard]
    const fetchMock = fakeApi({
      'GET /delivery-methods': () => jsonResponse(list),
      'DELETE /delivery-methods/1': () => {
        list = []
        return new Response(null, { status: 204 })
      },
    })
    renderRoutes(routes, '/dashboard/delivery')

    await user.click(
      await screen.findByRole('button', { name: 'Supprimer Standard' })
    )
    await user.click(
      within(await screen.findByRole('dialog')).getByRole('button', {
        name: 'Supprimer',
      })
    )

    expect(
      await screen.findByText('Aucun mode de livraison')
    ).toBeInTheDocument()
    expect(callsTo(fetchMock, 'DELETE /delivery-methods/1')).toHaveLength(1)
  })

  it('shows the menu entry only with delivery.manage', async () => {
    signIn(['products.read'])
    renderRoutes(routes, '/dashboard')

    const nav = await screen.findByRole('navigation', {
      name: 'Menu principal',
    })
    expect(
      within(nav).queryByRole('link', { name: 'Livraison' })
    ).not.toBeInTheDocument()
  })
})

describe('delivery method form', () => {
  it('creates a method with every section of the form', async () => {
    const user = userEvent.setup()
    signIn()
    let list = [standard]
    const fetchMock = fakeApi({
      'GET /delivery-methods': () => jsonResponse(list),
      'POST /delivery-methods': ({ body }) => {
        const created = {
          ...(body as DeliveryMethod),
          id: 3,
          estimatedDelay: '1 à 2 jours',
        }
        list = [...list, created]
        return jsonResponse(created, 201)
      },
    })
    renderRoutes(routes, '/dashboard/delivery')

    await user.click(await screen.findByRole('link', { name: 'Nouveau mode' }))
    expect(
      await screen.findByRole('heading', { name: 'Ajouter une livraison' })
    ).toBeInTheDocument()

    await user.type(screen.getByLabelText('Nom de la méthode'), 'Express')
    await user.click(screen.getByRole('radio', { name: /^Express/ }))
    const carrier = screen.getByLabelText('Qui assure la livraison ?')
    expect(carrier).toHaveValue('Mon propre service de livraison')
    await user.clear(carrier)
    await user.type(carrier, 'Navex')
    await user.type(screen.getByLabelText('Frais de livraison (DT)'), '12,5')
    await user.type(
      screen.getByLabelText('Livraison gratuite à partir de (DT)'),
      '150'
    )

    // Every governorate is selected by default: keep only Grand Tunis, without La Manouba.
    await user.click(
      screen.getByRole('button', { name: 'Tout désélectionner' })
    )
    await user.click(screen.getByRole('checkbox', { name: /^Grand Tunis/ }))
    await user.click(screen.getByRole('checkbox', { name: 'La Manouba' }))
    expect(screen.getByText('3 sur 4')).toBeInTheDocument()

    await user.type(screen.getByLabelText('Minimum (jours)'), '1')
    await user.type(screen.getByLabelText('Maximum (jours)'), '2')
    expect(screen.getByText('1 à 2 jours')).toBeInTheDocument()

    await user.click(screen.getByRole('radio', { name: /^Masqué/ }))
    await user.click(screen.getByRole('button', { name: 'Créer la méthode' }))

    // Back on the list.
    expect(
      await screen.findByRole('heading', { name: 'Livraison' })
    ).toBeInTheDocument()
    const [, init] = callsTo(fetchMock, 'POST /delivery-methods')[0]
    expect(JSON.parse(String(init?.body))).toEqual({
      name: 'Express',
      description: null,
      type: 'Express',
      carrier: 'Navex',
      fee: 12.5,
      freeShippingThreshold: 150,
      governorates: ['Ariana', 'Ben Arous', 'Tunis'],
      minDays: 1,
      maxDays: 2,
      isActive: false,
      sortOrder: 1,
    })
  })

  it('checks the amounts, zones and delay before calling the server', async () => {
    const user = userEvent.setup()
    signIn()
    const fetchMock = fakeApi({
      'GET /delivery-methods': () => jsonResponse([]),
    })
    renderRoutes(routes, '/dashboard/delivery/new')

    await user.type(
      await screen.findByLabelText('Nom de la méthode'),
      'Express'
    )
    await user.type(screen.getByLabelText('Frais de livraison (DT)'), '7,1234')
    await user.type(
      screen.getByLabelText('Livraison gratuite à partir de (DT)'),
      '0'
    )
    await user.click(
      screen.getByRole('button', { name: 'Tout désélectionner' })
    )
    await user.type(screen.getByLabelText('Minimum (jours)'), '5')
    await user.type(screen.getByLabelText('Maximum (jours)'), '2')
    await user.click(screen.getByRole('button', { name: 'Créer la méthode' }))

    expect(
      await screen.findByText('Montant invalide (exemple : 8,000).')
    ).toBeInTheDocument()
    expect(
      screen.getByText(
        'Le montant doit être supérieur à 0 (laissez vide sinon).'
      )
    ).toBeInTheDocument()
    expect(
      screen.getByText('Choisissez au moins un gouvernorat de livraison.')
    ).toBeInTheDocument()
    expect(
      screen.getByText('Le maximum ne peut pas être inférieur au minimum.')
    ).toBeInTheDocument()
    expect(callsTo(fetchMock, 'POST /delivery-methods')).toHaveLength(0)
  })

  it('shows the server message under the name field', async () => {
    const user = userEvent.setup()
    signIn()
    fakeApi({
      'GET /delivery-methods': () => jsonResponse([standard]),
      'POST /delivery-methods': () =>
        problemResponse(400, {
          errors: { name: ['Un mode de livraison porte déjà ce nom.'] },
        }),
    })
    renderRoutes(routes, '/dashboard/delivery/new')

    await user.type(
      await screen.findByLabelText('Nom de la méthode'),
      'Standard'
    )
    await user.type(screen.getByLabelText('Frais de livraison (DT)'), '7')
    await user.click(screen.getByRole('button', { name: 'Créer la méthode' }))

    expect(
      await screen.findByText('Un mode de livraison porte déjà ce nom.')
    ).toBeInTheDocument()
  })

  it('edits a method with its saved values filled in', async () => {
    const user = userEvent.setup()
    signIn()
    const fetchMock = fakeApi({
      'GET /delivery-methods': () => jsonResponse([standard, pickup]),
      'PUT /delivery-methods/2': ({ body }) =>
        jsonResponse({ ...(body as DeliveryMethod), id: 2 }),
    })
    renderRoutes(routes, '/dashboard/delivery')

    await user.click(
      await screen.findByRole('link', { name: 'Modifier Retrait en boutique' })
    )
    expect(
      await screen.findByRole('heading', { name: 'Retrait en boutique' })
    ).toBeInTheDocument()
    expect(
      screen.getByRole('radio', { name: /^Retrait en magasin/ })
    ).toBeChecked()
    expect(screen.getByLabelText('Frais de livraison (DT)')).toHaveValue(
      '0,000'
    )
    expect(screen.getByRole('checkbox', { name: /^Grand Tunis/ })).toBeChecked()
    expect(screen.getByRole('checkbox', { name: /^Sahel/ })).not.toBeChecked()
    expect(screen.getByRole('radio', { name: /^Masqué/ })).toBeChecked()

    await user.click(screen.getByRole('checkbox', { name: 'Sfax' }))
    await user.click(screen.getByRole('radio', { name: /^Proposé/ }))
    await user.click(screen.getByRole('button', { name: 'Enregistrer' }))

    await vi.waitFor(() =>
      expect(callsTo(fetchMock, 'PUT /delivery-methods/2')).toHaveLength(1)
    )
    const [, init] = callsTo(fetchMock, 'PUT /delivery-methods/2')[0]
    expect(JSON.parse(String(init?.body))).toMatchObject({
      name: 'Retrait en boutique',
      type: 'StorePickup',
      fee: 0,
      governorates: ['Ariana', 'Ben Arous', 'La Manouba', 'Sfax', 'Tunis'],
      minDays: null,
      maxDays: null,
      isActive: true,
      sortOrder: 1,
    })
  })

  it('says so when the method does not exist', async () => {
    signIn()
    fakeApi({ 'GET /delivery-methods': () => jsonResponse([standard]) })
    renderRoutes(routes, '/dashboard/delivery/99')

    expect(
      await screen.findByText('Ce mode de livraison est introuvable.')
    ).toBeInTheDocument()
  })
})

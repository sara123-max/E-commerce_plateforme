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
import type { PagedResult } from '@/types/api'
import type { Coupon } from './coupons-api'

function signIn(permissions = ['coupons.manage', 'orders.read']) {
  const session = merchantSession()
  startSession({ ...session, store: { ...session.store!, permissions } })
}

function paged<T>(items: T[]): PagedResult<T> {
  return {
    items,
    page: 1,
    pageSize: 20,
    total: items.length,
    totalPages: items.length ? 1 : 0,
  }
}

const ete: Coupon = {
  id: 1,
  code: 'ETE2026',
  type: 'Percentage',
  value: 15,
  startsOn: '2026-12-01',
  endsOn: '2026-12-31',
  maxUses: 100,
  usedCount: 3,
  isActive: true,
  state: 'Active',
}
const noel: Coupon = {
  id: 2,
  code: 'NOEL',
  type: 'FixedAmount',
  value: 20,
  startsOn: null,
  endsOn: null,
  maxUses: null,
  usedCount: 0,
  isActive: true,
  state: 'Scheduled',
}

beforeEach(() => resetSessionForTests({ status: 'anonymous' }))
afterEach(() => {
  vi.unstubAllGlobals()
  resetSessionForTests()
})

describe('coupons page', () => {
  it('lists the codes with their discount, dates, uses and state', async () => {
    signIn()
    fakeApi({ 'GET /coupons': () => jsonResponse(paged([ete, noel])) })
    renderRoutes(routes, '/dashboard/coupons')

    expect(
      await screen.findByRole('heading', { name: 'Coupons' })
    ).toBeInTheDocument()
    const rows = await screen.findAllByRole('row')
    expect(within(rows[1]).getByText('ETE2026')).toBeInTheDocument()
    expect(within(rows[1]).getByText('−15 %')).toBeInTheDocument()
    expect(
      within(rows[1]).getByText('Du 01/12/2026 au 31/12/2026')
    ).toBeInTheDocument()
    expect(within(rows[1]).getByText('3 / 100')).toBeInTheDocument()
    expect(within(rows[1]).getByText('Actif')).toBeInTheDocument()
    expect(within(rows[2]).getByText('−20,000 DT')).toBeInTheDocument()
    expect(within(rows[2]).getByText('Sans limite de date')).toBeInTheDocument()
    expect(within(rows[2]).getByText('Programmé')).toBeInTheDocument()
    // A used coupon is kept (orders show its code): it can only be switched off.
    expect(
      within(rows[1]).getByRole('button', { name: 'Supprimer ETE2026' })
    ).toBeDisabled()
    expect(
      within(rows[2]).getByRole('button', { name: 'Supprimer NOEL' })
    ).toBeEnabled()
  })

  it('shows the menu entry only to members who manage coupons', async () => {
    signIn(['orders.read'])
    renderRoutes(routes, '/dashboard')

    const nav = await screen.findByRole('navigation', {
      name: 'Menu principal',
    })
    expect(
      within(nav).queryByRole('link', { name: 'Coupons' })
    ).not.toBeInTheDocument()
    expect(
      within(nav).getByRole('link', { name: 'Commandes' })
    ).toBeInTheDocument()
  })

  it('creates a coupon: code in capitals, empty fields sent as no limit', async () => {
    const user = userEvent.setup()
    signIn()
    const fetchMock = fakeApi({
      'GET /coupons': () => jsonResponse(paged([])),
      'POST /coupons': ({ body }) =>
        jsonResponse({ ...noel, ...(body as object), id: 9 }, 201),
    })
    renderRoutes(routes, '/dashboard/coupons')

    await user.click(
      await screen.findByRole('button', { name: 'Nouveau coupon' })
    )
    const dialog = await screen.findByRole('dialog')
    await user.type(within(dialog).getByLabelText('Code'), 'bienvenue 10')
    await user.selectOptions(
      within(dialog).getByLabelText('Type de réduction'),
      'FixedAmount'
    )
    await user.type(within(dialog).getByLabelText('Réduction (DT)'), '12,5')
    await user.click(
      within(dialog).getByRole('button', { name: 'Créer le coupon' })
    )

    await vi.waitFor(() =>
      expect(screen.queryByRole('dialog')).not.toBeInTheDocument()
    )
    const [, init] = callsTo(fetchMock, 'POST /coupons')[0]
    expect(JSON.parse(String(init?.body))).toEqual({
      code: 'BIENVENUE10',
      type: 'FixedAmount',
      value: 12.5,
      startsOn: null,
      endsOn: null,
      maxUses: null,
      isActive: true,
    })
  })

  it('checks the fields before sending and shows the server’s answer on the code', async () => {
    const user = userEvent.setup()
    signIn()
    const fetchMock = fakeApi({
      'GET /coupons': () => jsonResponse(paged([])),
      'POST /coupons': () =>
        problemResponse(400, {
          errors: { code: ['Ce code existe déjà dans votre boutique.'] },
        }),
    })
    renderRoutes(routes, '/dashboard/coupons')

    await user.click(
      await screen.findByRole('button', { name: 'Nouveau coupon' })
    )
    const dialog = await screen.findByRole('dialog')
    await user.type(within(dialog).getByLabelText('Code'), 'ab')
    await user.type(within(dialog).getByLabelText('Réduction (%)'), '150')
    await user.click(
      within(dialog).getByRole('button', { name: 'Créer le coupon' })
    )

    expect(within(dialog).getByText(/3 à 30 caractères/)).toBeInTheDocument()
    expect(within(dialog).getByText(/entre 0 et 100/)).toBeInTheDocument()
    expect(callsTo(fetchMock, 'POST /coupons')).toHaveLength(0)

    await user.clear(within(dialog).getByLabelText('Code'))
    await user.type(within(dialog).getByLabelText('Code'), 'ETE2026')
    await user.clear(within(dialog).getByLabelText('Réduction (%)'))
    await user.type(within(dialog).getByLabelText('Réduction (%)'), '10')
    await user.click(
      within(dialog).getByRole('button', { name: 'Créer le coupon' })
    )

    expect(
      await within(dialog).findByText(
        'Ce code existe déjà dans votre boutique.'
      )
    ).toBeInTheDocument()
    expect(screen.getByRole('dialog')).toBeInTheDocument()
  })

  it('switches a coupon off and deletes an unused one', async () => {
    const user = userEvent.setup()
    signIn()
    const fetchMock = fakeApi({
      'GET /coupons': () => jsonResponse(paged([ete, noel])),
      'PUT /coupons/1': ({ body }) =>
        jsonResponse({ ...ete, ...(body as object), state: 'Inactive' }),
      'DELETE /coupons/2': () => new Response(null, { status: 204 }),
    })
    renderRoutes(routes, '/dashboard/coupons')

    await user.click(
      await screen.findByRole('button', { name: 'Modifier ETE2026' })
    )
    const dialog = await screen.findByRole('dialog')
    expect(within(dialog).getByLabelText('Code')).toHaveValue('ETE2026')
    expect(within(dialog).getByText(/Déjà utilisé 3 fois/)).toBeInTheDocument()
    await user.click(within(dialog).getByRole('checkbox', { name: /actif/ }))
    await user.click(
      within(dialog).getByRole('button', { name: 'Enregistrer' })
    )

    await vi.waitFor(() =>
      expect(callsTo(fetchMock, 'PUT /coupons/1')).toHaveLength(1)
    )
    const [, init] = callsTo(fetchMock, 'PUT /coupons/1')[0]
    expect(JSON.parse(String(init?.body))).toMatchObject({
      code: 'ETE2026',
      value: 15,
      startsOn: '2026-12-01',
      endsOn: '2026-12-31',
      maxUses: 100,
      isActive: false,
    })

    await user.click(screen.getByRole('button', { name: 'Supprimer NOEL' }))
    await user.click(
      within(await screen.findByRole('dialog')).getByRole('button', {
        name: 'Supprimer',
      })
    )
    await vi.waitFor(() =>
      expect(callsTo(fetchMock, 'DELETE /coupons/2')).toHaveLength(1)
    )
  })
})

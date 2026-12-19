import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { screen, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { routes } from '@/app/router'
import { renderRoutes } from '@/test/render'
import { callsTo, fakeApi, jsonResponse } from '@/test/fake-api'
import { merchantSession } from '@/test/auth-fixtures'
import {
  resetSessionForTests,
  startSession,
} from '@/features/auth/session/session'
import type { AppNotification } from './notifications-api'

function signIn() {
  const session = merchantSession()
  startSession({
    ...session,
    store: { ...session.store!, permissions: ['orders.read'] },
  })
}

const newOrder = (
  overrides: Partial<AppNotification> = {}
): AppNotification => ({
  id: 5,
  type: 'NewOrder',
  title: 'Nouvelle commande #1001',
  body: 'Sami Trabelsi — 107,000 TND — paiement à la livraison',
  link: '/dashboard/orders/1001',
  orderNumber: 1001,
  createdAt: '2026-12-18T10:00:00Z',
  isRead: false,
  ...overrides,
})

beforeEach(() => resetSessionForTests({ status: 'anonymous' }))
afterEach(() => {
  vi.unstubAllGlobals()
  resetSessionForTests()
})

describe('notification bell', () => {
  it('shows the unread count and the latest notifications, and opens one', async () => {
    const user = userEvent.setup()
    signIn()
    let unread = 2
    const fetchMock = fakeApi({
      'GET /notifications/unread-count': () => jsonResponse({ count: unread }),
      'GET /notifications': () =>
        jsonResponse({
          items: [
            newOrder(),
            newOrder({
              id: 4,
              title: 'Nouvelle commande #1000',
              isRead: true,
              link: '/dashboard/orders/1000',
            }),
          ],
          page: 1,
          pageSize: 10,
          total: 2,
          totalPages: 1,
        }),
      'POST /notifications/5/read': () => {
        unread = 1
        return new Response(null, { status: 204 })
      },
      'GET /orders/1001': () => new Response(null, { status: 404 }),
    })
    renderRoutes(routes, '/dashboard')

    const bell = await screen.findByRole('button', {
      name: 'Notifications, 2 non lues',
    })
    await user.click(bell)
    const panel = await screen.findByRole('dialog', { name: 'Notifications' })
    expect(
      within(panel).getByText('Nouvelle commande #1001')
    ).toHaveTextContent('(non lue)')
    expect(within(panel).getAllByText(/107,000 TND/)).toHaveLength(2)

    await user.click(
      within(panel).getByRole('button', { name: /Nouvelle commande #1001/ })
    )

    await vi.waitFor(() =>
      expect(callsTo(fetchMock, 'POST /notifications/5/read')).toHaveLength(1)
    )
    expect(
      await screen.findByText(
        "Cette commande n'existe pas dans votre boutique."
      )
    ).toBeInTheDocument() // the order page opened
    expect(
      await screen.findByRole('button', { name: 'Notifications, 1 non lue' })
    ).toBeInTheDocument()
  })

  it('marks every notification read', async () => {
    const user = userEvent.setup()
    signIn()
    let unread = 3
    const fetchMock = fakeApi({
      'GET /notifications/unread-count': () => jsonResponse({ count: unread }),
      'GET /notifications': () =>
        jsonResponse({
          items: [newOrder()],
          page: 1,
          pageSize: 10,
          total: 1,
          totalPages: 1,
        }),
      'POST /notifications/read-all': () => {
        unread = 0
        return jsonResponse({ count: 3 })
      },
    })
    renderRoutes(routes, '/dashboard')

    await user.click(
      await screen.findByRole('button', { name: 'Notifications, 3 non lues' })
    )
    await user.click(
      await screen.findByRole('button', { name: 'Tout marquer comme lu' })
    )

    expect(
      await screen.findByRole('button', { name: 'Notifications' })
    ).toBeInTheDocument()
    expect(callsTo(fetchMock, 'POST /notifications/read-all')).toHaveLength(1)
  })

  it('says when there is nothing', async () => {
    const user = userEvent.setup()
    signIn()
    fakeApi({
      'GET /notifications/unread-count': () => jsonResponse({ count: 0 }),
      'GET /notifications': () =>
        jsonResponse({
          items: [],
          page: 1,
          pageSize: 10,
          total: 0,
          totalPages: 0,
        }),
    })
    renderRoutes(routes, '/dashboard')

    await user.click(
      await screen.findByRole('button', { name: 'Notifications' })
    )
    expect(await screen.findByText('Aucune notification.')).toBeInTheDocument()
  })
})

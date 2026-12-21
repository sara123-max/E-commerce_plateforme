import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { routes } from '@/app/router'
import { renderRoutes } from '@/test/render'
import { callsTo, fakeApi, jsonResponse } from '@/test/fake-api'
import { merchantSession } from '@/test/auth-fixtures'
import {
  resetSessionForTests,
  sessionStore,
  startSession,
} from '@/features/auth/session/session'
import type { Membership } from '@/features/auth/api/types'

const memberships: Membership[] = [
  {
    storeId: 7,
    storeName: 'Fashion Store',
    subdomain: 'fashion',
    role: 'Owner',
    status: 'Active',
    isCurrent: true,
  },
  {
    storeId: 9,
    storeName: 'Deco Maison',
    subdomain: 'deco',
    role: 'OrderManager',
    status: 'Active',
    isCurrent: false,
  },
  {
    storeId: 11,
    storeName: 'Ancienne boutique',
    subdomain: 'old',
    role: 'ProductManager',
    status: 'Disabled',
    isCurrent: false,
  },
]

function api() {
  const deco = merchantSession({
    accessToken: 'access-deco',
    store: {
      id: 9,
      name: 'Deco Maison',
      subdomain: 'deco',
      role: 'OrderManager',
      permissions: [],
      isPlatformAccess: false,
    },
  })
  return fakeApi({
    'GET /account/memberships': () => jsonResponse(memberships),
    'POST /auth/switch-store': () => jsonResponse(deco),
    'GET /notifications/unread-count': () => jsonResponse({ count: 0 }),
  })
}

beforeEach(() => {
  resetSessionForTests({ status: 'anonymous' })
  window.localStorage.clear()
})
afterEach(() => {
  vi.unstubAllGlobals()
  resetSessionForTests()
  delete document.documentElement.dataset.dashTheme
})

describe('merchant dashboard layout', () => {
  it('links to the shop storefront in a new tab', async () => {
    startSession(
      merchantSession({
        store: { ...merchantSession().store!, permissions: [] },
      })
    )
    api()
    renderRoutes(routes, '/dashboard')

    const link = await screen.findByRole('link', {
      name: 'Voir ma boutique en ligne (nouvel onglet)',
    })
    expect(link).toHaveAttribute(
      'href',
      `${window.location.protocol}//fashion.${window.location.host}/`
    )
    expect(link).toHaveAttribute('target', '_blank')
    expect(link).toHaveAttribute('rel', 'noopener noreferrer')
  })

  it('is blue by default and remembers the grey theme', async () => {
    startSession(
      merchantSession({
        store: { ...merchantSession().store!, permissions: [] },
      })
    )
    api()
    const user = userEvent.setup()
    renderRoutes(routes, '/dashboard')

    const toggle = await screen.findByRole('switch', { name: 'Thème bleu' })
    expect(toggle).toHaveAttribute('aria-checked', 'true')
    expect(document.documentElement.dataset.dashTheme).toBe('blue')

    await user.click(toggle)

    expect(document.documentElement.dataset.dashTheme).toBe('grey')
    expect(toggle).toHaveAttribute('aria-checked', 'false')
    expect(window.localStorage.getItem('tunishop.dashboard-theme')).toBe('grey')

    await user.click(toggle)
    expect(document.documentElement.dataset.dashTheme).toBe('blue')
  })

  it('lists the active shops of the account and switches to another one', async () => {
    startSession(
      merchantSession({
        store: { ...merchantSession().store!, permissions: [] },
      })
    )
    const fetchMock = api()
    const user = userEvent.setup()
    renderRoutes(routes, '/dashboard')

    await user.click(
      await screen.findByRole('button', {
        name: 'Compte de Amina Ben Ali, boutique Fashion Store : changer de boutique',
      })
    )
    expect(
      await screen.findByRole('menuitem', { name: /Deco Maison/ })
    ).toBeInTheDocument()
    expect(screen.queryByText('Ancienne boutique')).not.toBeInTheDocument() // disabled membership

    await user.click(screen.getByRole('menuitem', { name: /Deco Maison/ }))

    await waitFor(() => {
      const state = sessionStore.getSnapshot()
      expect(state.status === 'authenticated' && state.session.store?.id).toBe(
        9
      )
    })
    const [call] = callsTo(fetchMock, 'POST /auth/switch-store')
    expect(JSON.parse(String(call[1]?.body))).toEqual({ storeId: 9 })
  })
})

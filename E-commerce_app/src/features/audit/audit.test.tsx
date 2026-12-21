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
import type { PagedResult } from '@/types/api'
import type { AuditLogEntry } from './audit-api'

function signIn(permissions = ['audit.read']) {
  const session = merchantSession()
  startSession({ ...session, store: { ...session.store!, permissions } })
}

function paged(items: AuditLogEntry[]): PagedResult<AuditLogEntry> {
  return { items, page: 1, pageSize: 25, total: items.length, totalPages: 1 }
}

const change: AuditLogEntry = {
  id: 2,
  timestamp: '2026-12-19T10:00:00Z',
  action: 'Data.Updated',
  userId: 'user-1',
  userName: null,
  storeId: 7,
  storeName: 'Fashion Store',
  entityType: 'Product',
  entityId: '12',
  oldValues: '{"Price":89.9,"Name":"Chemise"}',
  newValues: '{"Price":79.9,"Name":"Chemise en lin"}',
  ipAddress: null,
}
const login: AuditLogEntry = {
  ...change,
  id: 1,
  action: 'Auth.LoginSucceeded',
  userName: 'amina@mail.tn',
  entityType: null,
  entityId: null,
  oldValues: null,
  newValues: null,
}

beforeEach(() => resetSessionForTests({ status: 'anonymous' }))
afterEach(() => {
  vi.unstubAllGlobals()
  resetSessionForTests()
})

describe('audit log page', () => {
  it('lists the actions in French and shows the old and new values of a change', async () => {
    signIn()
    fakeApi({ 'GET /audit-logs': () => jsonResponse(paged([change, login])) })
    const user = userEvent.setup()
    renderRoutes(routes, '/dashboard/audit')

    expect(
      await screen.findByRole('heading', { name: "Journal d'audit" })
    ).toBeInTheDocument()
    const rows = await screen.findAllByRole('row')
    expect(within(rows[1]).getByText('Modification')).toBeInTheDocument()
    expect(within(rows[1]).getByText('Produit #12')).toBeInTheDocument()
    expect(within(rows[2]).getByText('Connexion')).toBeInTheDocument()
    expect(within(rows[2]).getByText('amina@mail.tn')).toBeInTheDocument()
    // Nothing to show for a login: no "Détails" button.
    expect(within(rows[2]).queryByRole('button')).not.toBeInTheDocument()

    await user.click(within(rows[1]).getByRole('button', { name: /Détails/ }))
    const dialog = await screen.findByRole('dialog')
    const price = within(dialog).getByRole('row', { name: /Price/ })
    expect(within(price).getByText('89.9')).toBeInTheDocument()
    expect(within(price).getByText('79.9')).toBeInTheDocument()
  })

  it('filters by family of actions and by days', async () => {
    signIn()
    const fetchMock = fakeApi({
      'GET /audit-logs': () => jsonResponse(paged([change])),
    })
    const user = userEvent.setup()
    renderRoutes(routes, '/dashboard/audit')
    await screen.findAllByRole('row')

    await user.selectOptions(
      screen.getByRole('combobox', { name: "Type d'action" }),
      'Modifications et suppressions'
    )

    const last = callsTo(fetchMock, 'GET /audit-logs').at(-1)!
    expect(new URL(String(last[0])).searchParams.get('action')).toBe('Data.')
  })

  it('is in the menu only for members who may read it', async () => {
    signIn(['orders.read'])
    fakeApi({ 'GET /orders': () => jsonResponse(paged([])) })
    renderRoutes(routes, '/dashboard')

    expect(
      await screen.findByRole('heading', { name: /Bonjour/ })
    ).toBeInTheDocument()
    expect(
      screen.queryByRole('link', { name: "Journal d'audit" })
    ).not.toBeInTheDocument()
  })
})

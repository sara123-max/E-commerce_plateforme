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
import type { Category } from './categories-api'

const writer = ['products.read', 'products.write', 'categories.write']

function signIn(permissions = writer) {
  const session = merchantSession()
  startSession({ ...session, store: { ...session.store!, permissions } })
}

const femme: Category = {
  id: 1,
  name: 'Femme',
  parentId: null,
  productCount: 0,
  childCount: 1,
}
const robes: Category = {
  id: 2,
  name: 'Robes',
  parentId: 1,
  productCount: 3,
  childCount: 0,
}

beforeEach(() => resetSessionForTests({ status: 'anonymous' }))
afterEach(() => {
  vi.unstubAllGlobals()
  resetSessionForTests()
})

describe('dashboard layout', () => {
  it('shows the menu entries allowed by the role and highlights the current page', async () => {
    signIn()
    fakeApi({ 'GET /categories': () => jsonResponse([]) })
    renderRoutes(routes, '/dashboard/categories')

    const nav = await screen.findByRole('navigation', {
      name: 'Menu principal',
    })
    expect(
      within(nav).getByRole('link', { name: 'Catégories' })
    ).toHaveAttribute('aria-current', 'page')
    expect(
      within(nav).getByRole('link', { name: 'Tableau de bord' })
    ).not.toHaveAttribute('aria-current')
  })

  it('hides the catalogue for a role without products.read', async () => {
    signIn([])
    renderRoutes(routes, '/dashboard')

    const nav = await screen.findByRole('navigation', {
      name: 'Menu principal',
    })
    expect(
      within(nav).queryByRole('link', { name: 'Catégories' })
    ).not.toBeInTheDocument()
  })

  it('reduces the sidebar to its icons and keeps the names for screen readers', async () => {
    const user = userEvent.setup()
    signIn()
    renderRoutes(routes, '/dashboard')

    await user.click(
      await screen.findByRole('button', { name: 'Réduire le menu' })
    )

    expect(
      screen.getByRole('button', { name: 'Agrandir le menu' })
    ).toBeInTheDocument()
    expect(
      screen.getByRole('link', { name: 'Tableau de bord' })
    ).toHaveAttribute('title', 'Tableau de bord')
  })
})

describe('categories page', () => {
  it('shows the categories as a tree with their counts', async () => {
    signIn()
    fakeApi({ 'GET /categories': () => jsonResponse([robes, femme]) })
    renderRoutes(routes, '/dashboard/categories')

    const rows = await screen.findAllByRole('row')
    // Header, then the parent before its sub-category.
    expect(rows.map((row) => row.textContent)).toEqual([
      expect.stringContaining('Nom'),
      expect.stringContaining('Femme'),
      expect.stringContaining('Robes'),
    ])
    expect(within(rows[2]).getByText('3')).toBeInTheDocument()
    expect(screen.getByText('2 catégories')).toBeInTheDocument()
  })

  it('creates a sub-category and reloads the list', async () => {
    const user = userEvent.setup()
    signIn()
    let list = [femme]
    const fetchMock = fakeApi({
      'GET /categories': () => jsonResponse(list),
      'POST /categories': ({ body }) => {
        const created = {
          ...(body as Category),
          id: 3,
          productCount: 0,
          childCount: 0,
        }
        list = [...list, created]
        return jsonResponse(created, 201)
      },
    })
    renderRoutes(routes, '/dashboard/categories')

    await user.click(
      await screen.findByRole('button', {
        name: 'Ajouter une sous-catégorie à Femme',
      })
    )
    const dialog = await screen.findByRole('dialog')
    expect(within(dialog).getByLabelText('Catégorie parente')).toHaveValue('1')
    await user.type(within(dialog).getByLabelText('Nom'), 'Chaussures')
    await user.click(
      within(dialog).getByRole('button', { name: 'Créer la catégorie' })
    )

    expect(await screen.findByText('Chaussures')).toBeInTheDocument()
    const [, init] = callsTo(fetchMock, 'POST /categories')[0]
    expect(JSON.parse(String(init?.body))).toEqual({
      name: 'Chaussures',
      parentId: 1,
    })
  })

  it('shows the server message under the name field', async () => {
    const user = userEvent.setup()
    signIn()
    fakeApi({
      'GET /categories': () => jsonResponse([femme]),
      'POST /categories': () =>
        problemResponse(400, {
          errors: { name: ['Une catégorie porte déjà ce nom à cet endroit.'] },
        }),
    })
    renderRoutes(routes, '/dashboard/categories')

    await user.click(
      await screen.findByRole('button', { name: 'Nouvelle catégorie' })
    )
    const dialog = await screen.findByRole('dialog')
    await user.type(within(dialog).getByLabelText('Nom'), 'Femme')
    await user.click(
      within(dialog).getByRole('button', { name: 'Créer la catégorie' })
    )

    expect(
      await within(dialog).findByText(
        'Une catégorie porte déjà ce nom à cet endroit.'
      )
    ).toBeInTheDocument()
  })

  it('does not offer a category or its sub-categories as its own parent', async () => {
    const user = userEvent.setup()
    signIn()
    const homme: Category = { ...femme, id: 3, name: 'Homme', childCount: 0 }
    fakeApi({ 'GET /categories': () => jsonResponse([femme, robes, homme]) })
    renderRoutes(routes, '/dashboard/categories')

    await user.click(
      await screen.findByRole('button', { name: 'Modifier Femme' })
    )
    const select = within(await screen.findByRole('dialog')).getByLabelText(
      'Catégorie parente'
    )

    const options = within(select)
      .getAllByRole('option')
      .map((o) => o.textContent?.trim())
    expect(options).toEqual(['Aucune (catégorie principale)', 'Homme'])
  })

  it('deletes an empty category after confirmation', async () => {
    const user = userEvent.setup()
    signIn()
    const empty: Category = { ...femme, childCount: 0 }
    let list = [empty]
    const fetchMock = fakeApi({
      'GET /categories': () => jsonResponse(list),
      'DELETE /categories/1': () => {
        list = []
        return new Response(null, { status: 204 })
      },
    })
    renderRoutes(routes, '/dashboard/categories')

    await user.click(
      await screen.findByRole('button', { name: 'Supprimer Femme' })
    )
    await user.click(
      within(await screen.findByRole('dialog')).getByRole('button', {
        name: 'Supprimer',
      })
    )

    expect(
      await screen.findByText("Aucune catégorie pour l'instant")
    ).toBeInTheDocument()
    expect(callsTo(fetchMock, 'DELETE /categories/1')).toHaveLength(1)
  })

  it('refuses to delete a category that still has content', async () => {
    const user = userEvent.setup()
    signIn()
    const fetchMock = fakeApi({
      'GET /categories': () => jsonResponse([femme, robes]),
    })
    renderRoutes(routes, '/dashboard/categories')

    await user.click(
      await screen.findByRole('button', { name: 'Supprimer Femme' })
    )

    expect(screen.queryByRole('dialog')).not.toBeInTheDocument()
    expect(callsTo(fetchMock, 'DELETE /categories/1')).toHaveLength(0)
  })

  it('is read-only for a role without categories.write', async () => {
    signIn(['products.read'])
    fakeApi({ 'GET /categories': () => jsonResponse([femme, robes]) })
    renderRoutes(routes, '/dashboard/categories')

    expect(await screen.findByText('Robes')).toBeInTheDocument()
    expect(
      screen.queryByRole('button', { name: 'Nouvelle catégorie' })
    ).not.toBeInTheDocument()
    expect(
      screen.queryByRole('button', { name: 'Modifier Femme' })
    ).not.toBeInTheDocument()
  })
})

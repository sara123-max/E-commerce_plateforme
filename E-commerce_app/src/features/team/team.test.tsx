import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { screen, waitFor, within } from '@testing-library/react'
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
import type { StoreRole } from '@/features/auth/api/types'
import type { InvitationPreview, Team, TeamInvitation } from './team-api'

function signIn(role: StoreRole = 'Owner') {
  const session = merchantSession()
  startSession({
    ...session,
    store: { ...session.store!, role, permissions: ['members.manage'] },
  })
}

const inMinutes = (minutes: number) =>
  new Date(Date.now() + minutes * 60_000).toISOString()

const invitation: TeamInvitation = {
  id: 4,
  channel: 'Email',
  contact: 'sami@mail.tn',
  role: 'OrderManager',
  status: 'Pending',
  invitedAt: inMinutes(-60),
  expiresAt: inMinutes(7 * 24 * 60),
  lastSentAt: inMinutes(-60),
  sendCount: 1,
  resendAvailableAt: inMinutes(-59),
  canManage: true,
}

function team(overrides: Partial<Team> = {}): Team {
  return {
    seats: { used: 3, max: 10, available: 7 },
    members: [
      {
        userId: 'user-1',
        fullName: 'Amina Ben Ali',
        email: 'amina@mail.tn',
        phone: null,
        role: 'Owner',
        status: 'Active',
        invitedAt: null,
        joinedAt: '2026-12-01T10:00:00Z',
        isCurrentUser: true,
        canManage: false,
      },
      {
        userId: 'user-2',
        fullName: 'Youssef Gharbi',
        email: 'youssef@mail.tn',
        phone: null,
        role: 'ProductManager',
        status: 'Active',
        invitedAt: '2026-12-02T10:00:00Z',
        joinedAt: '2026-12-03T10:00:00Z',
        isCurrentUser: false,
        canManage: true,
      },
    ],
    invitations: [invitation],
    ...overrides,
  }
}

function api(data: Team = team()) {
  return fakeApi({
    'GET /store/team': () => jsonResponse(data),
    'POST /store/team/invitations': () =>
      jsonResponse({ ...invitation, id: 5, contact: 'leila@mail.tn' }, 201),
    'POST /store/team/invitations/4/resend': () => jsonResponse(invitation),
    'DELETE /store/team/invitations/4': () =>
      new Response(null, { status: 204 }),
    'POST /store/members/user-2/disable': () =>
      new Response(null, { status: 204 }),
  })
}

beforeEach(() => resetSessionForTests({ status: 'anonymous' }))
afterEach(() => {
  vi.unstubAllGlobals()
  resetSessionForTests()
})

describe('team page', () => {
  it('shows the seats, the members and the pending invitations', async () => {
    signIn()
    api()
    renderRoutes(routes, '/dashboard/team')

    const seats = await screen.findByRole('region', {
      name: "Places de l'offre",
    })
    expect(within(seats).getByText('7 places disponibles')).toBeInTheDocument()
    expect(within(seats).getByRole('progressbar')).toHaveAttribute(
      'aria-valuenow',
      '3'
    )

    const members = screen.getByRole('region', { name: 'Membres' })
    expect(within(members).getByText('Vous')).toBeInTheDocument()
    expect(
      within(members).getByText('Gestionnaire produits')
    ).toBeInTheDocument()
    // The Owner's own row has no action; the product manager's has.
    expect(
      within(members).getAllByRole('button', { name: 'Désactiver' })
    ).toHaveLength(1)

    const invitations = screen.getByRole('region', {
      name: 'Invitations en attente',
    })
    expect(within(invitations).getByText('sami@mail.tn')).toBeInTheDocument()
    expect(within(invitations).getByText('En attente')).toBeInTheDocument()
  })

  it('lets the Owner invite any role but Owner, and sends the contact and the role', async () => {
    signIn('Owner')
    const fetchMock = api()
    const user = userEvent.setup()
    renderRoutes(routes, '/dashboard/team')

    await user.click(
      await screen.findByRole('button', { name: 'Inviter un membre' })
    )
    const dialog = await screen.findByRole('dialog')
    const role = within(dialog).getByLabelText('Rôle')
    expect(
      within(role)
        .getAllByRole('option')
        .map((o) => o.textContent)
    ).toEqual([
      'Administrateur',
      'Gestionnaire produits',
      'Gestionnaire commandes',
      'Service client',
    ])

    await user.click(
      within(dialog).getByRole('button', { name: "Envoyer l'invitation" })
    )
    expect(
      await within(dialog).findByText(/Indiquez l'adresse e-mail/)
    ).toBeInTheDocument()

    await user.type(
      within(dialog).getByLabelText('E-mail ou téléphone'),
      'leila@mail.tn'
    )
    await user.selectOptions(role, 'Administrator')
    await user.click(
      within(dialog).getByRole('button', { name: "Envoyer l'invitation" })
    )

    await waitFor(() =>
      expect(screen.queryByRole('dialog')).not.toBeInTheDocument()
    )
    const [call] = callsTo(fetchMock, 'POST /store/team/invitations')
    expect(JSON.parse(String(call[1]?.body))).toEqual({
      contact: 'leila@mail.tn',
      role: 'Administrator',
    })
  })

  it('lets an Administrator invite only the roles below Administrator', async () => {
    signIn('Administrator')
    api()
    const user = userEvent.setup()
    renderRoutes(routes, '/dashboard/team')

    await user.click(
      await screen.findByRole('button', { name: 'Inviter un membre' })
    )
    const role = within(await screen.findByRole('dialog')).getByLabelText(
      'Rôle'
    )
    expect(
      within(role)
        .getAllByRole('option')
        .map((o) => o.textContent)
    ).toEqual([
      'Gestionnaire produits',
      'Gestionnaire commandes',
      'Service client',
    ])
  })

  it('blocks a new invitation when every seat is used', async () => {
    signIn()
    api(team({ seats: { used: 2, max: 2, available: 0 } }))
    renderRoutes(routes, '/dashboard/team')

    expect(
      await screen.findByText(/Toutes les places sont utilisées/)
    ).toBeInTheDocument()
    expect(
      screen.getByRole('button', { name: 'Inviter un membre' })
    ).toBeDisabled()
    expect(
      screen.getByRole('link', { name: 'Passer à une offre supérieure' })
    ).toHaveAttribute('href', '/dashboard/subscription')
  })

  it('disables a member after confirmation', async () => {
    signIn()
    const fetchMock = api()
    const user = userEvent.setup()
    renderRoutes(routes, '/dashboard/team')

    await user.click(await screen.findByRole('button', { name: 'Désactiver' }))
    const dialog = await screen.findByRole('dialog')
    expect(
      within(dialog).getByText('Désactiver Youssef Gharbi ?')
    ).toBeInTheDocument()
    await user.click(within(dialog).getByRole('button', { name: 'Désactiver' }))

    await waitFor(() =>
      expect(
        callsTo(fetchMock, 'POST /store/members/user-2/disable')
      ).toHaveLength(1)
    )
  })

  it('resends and cancels an invitation, and waits a minute between two sends', async () => {
    signIn()
    const fetchMock = api()
    const user = userEvent.setup()
    renderRoutes(routes, '/dashboard/team')

    await user.click(await screen.findByRole('button', { name: 'Renvoyer' }))
    await waitFor(() =>
      expect(
        callsTo(fetchMock, 'POST /store/team/invitations/4/resend')
      ).toHaveLength(1)
    )

    await user.click(
      screen.getByRole('button', {
        name: "Annuler l'invitation de sami@mail.tn",
      })
    )
    const dialog = await screen.findByRole('dialog')
    await user.click(
      within(dialog).getByRole('button', { name: "Annuler l'invitation" })
    )
    await waitFor(() =>
      expect(
        callsTo(fetchMock, 'DELETE /store/team/invitations/4')
      ).toHaveLength(1)
    )
  })

  it('disables "Renvoyer" during the 1-minute wait and after 5 sends', async () => {
    signIn()
    api(
      team({
        invitations: [
          { ...invitation, id: 4, resendAvailableAt: inMinutes(1) },
          { ...invitation, id: 6, contact: 'max@mail.tn', sendCount: 5 },
        ],
      })
    )
    renderRoutes(routes, '/dashboard/team')

    const buttons = await screen.findAllByRole('button', { name: 'Renvoyer' })
    expect(buttons).toHaveLength(2)
    buttons.forEach((button) => expect(button).toBeDisabled())
  })
})

describe('invitation page', () => {
  const preview: InvitationPreview = {
    storeName: 'Fashion Girl',
    role: 'OrderManager',
    channel: 'Email',
    contact: 's***@mail.tn',
    expiresAt: inMinutes(60),
    hasAccount: false,
  }

  function invitationApi(found: InvitationPreview = preview) {
    return fakeApi({
      'POST /auth/invitations/lookup': ({ body }) =>
        (body as { token: string }).token === 'tok-123'
          ? jsonResponse(found)
          : jsonResponse(
              {
                title: 'One or more validation errors occurred.',
                status: 400,
                errors: { token: ["Ce lien d'invitation n'est plus valide."] },
              },
              400
            ),
      'POST /auth/invitations/accept': () =>
        jsonResponse(
          merchantSession({
            store: {
              id: 1,
              name: 'Fashion Girl',
              subdomain: 'fashion-girl',
              role: 'OrderManager',
              permissions: [],
              isPlatformAccess: false,
            },
          })
        ),
    })
  }

  it('creates an account from the link, without sending the current session', async () => {
    // Signed in to ANOTHER shop: the invitation must not be tied to it.
    startSession(merchantSession())
    const fetchMock = invitationApi()
    const user = userEvent.setup()
    renderRoutes(routes, '/invitation#token=tok-123')

    expect(
      await screen.findByRole('heading', { name: 'Rejoindre Fashion Girl' })
    ).toBeInTheDocument()
    expect(screen.getByText('Gestionnaire commandes')).toBeInTheDocument()
    expect(screen.getByText(/Pour s\*\*\*@mail\.tn/)).toBeInTheDocument()

    await user.click(
      screen.getByRole('button', { name: 'Rejoindre la boutique' })
    )
    expect(
      await screen.findByText('Le nom complet est obligatoire.')
    ).toBeInTheDocument()

    await user.type(screen.getByLabelText('Nom complet'), 'Sami Trabelsi')
    await user.type(screen.getByLabelText('Mot de passe'), 'Secret123')
    await user.type(
      screen.getByLabelText('Confirmer le mot de passe'),
      'Secret123'
    )
    await user.click(
      screen.getByRole('button', { name: 'Rejoindre la boutique' })
    )

    await waitFor(() => {
      const state = sessionStore.getSnapshot()
      expect(
        state.status === 'authenticated' && state.session.store?.name
      ).toBe('Fashion Girl')
    })
    const [lookup] = callsTo(fetchMock, 'POST /auth/invitations/lookup')
    const [accept] = callsTo(fetchMock, 'POST /auth/invitations/accept')
    expect(new Headers(lookup[1]?.headers).has('Authorization')).toBe(false)
    expect(new Headers(accept[1]?.headers).has('Authorization')).toBe(false)
    expect(JSON.parse(String(accept[1]?.body))).toEqual({
      token: 'tok-123',
      fullName: 'Sami Trabelsi',
      password: 'Secret123',
    })
  })

  it('asks only the password of an existing account', async () => {
    const fetchMock = invitationApi({ ...preview, hasAccount: true })
    const user = userEvent.setup()
    renderRoutes(routes, '/invitation#token=tok-123')

    await screen.findByRole('heading', { name: 'Rejoindre Fashion Girl' })
    expect(screen.queryByLabelText('Nom complet')).not.toBeInTheDocument()
    expect(
      screen.queryByLabelText('Confirmer le mot de passe')
    ).not.toBeInTheDocument()

    await user.type(screen.getByLabelText('Mot de passe'), 'MonMotDePasse1')
    await user.click(
      screen.getByRole('button', { name: 'Rejoindre la boutique' })
    )

    await waitFor(() =>
      expect(callsTo(fetchMock, 'POST /auth/invitations/accept')).toHaveLength(
        1
      )
    )
    const [accept] = callsTo(fetchMock, 'POST /auth/invitations/accept')
    expect(JSON.parse(String(accept[1]?.body))).toEqual({
      token: 'tok-123',
      fullName: null,
      password: 'MonMotDePasse1',
    })
  })

  it('explains that an unknown, used or expired link no longer works', async () => {
    invitationApi()
    renderRoutes(routes, '/invitation#token=old-link')

    expect(
      await screen.findByRole('heading', { name: "Lien d'invitation invalide" })
    ).toBeInTheDocument()
    expect(screen.getByText(/n'est plus valide/)).toBeInTheDocument()
  })

  it('handles a link without any token', async () => {
    invitationApi()
    renderRoutes(routes, '/invitation')

    expect(
      await screen.findByRole('heading', { name: "Lien d'invitation invalide" })
    ).toBeInTheDocument()
  })
})

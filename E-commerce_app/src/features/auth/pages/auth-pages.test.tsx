import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { routes } from '@/app/router'
import { renderRoutes } from '@/test/render'
import {
  callsTo,
  fakeApi,
  jsonResponse,
  problemResponse,
} from '@/test/fake-api'
import { merchantSession, superAdminSession } from '@/test/auth-fixtures'
import { resetSessionForTests, startSession } from '../session/session'

beforeEach(() => resetSessionForTests({ status: 'anonymous' }))
afterEach(() => {
  vi.unstubAllGlobals()
  resetSessionForTests()
})

describe('login page', () => {
  it('shows French validation messages for an empty form', async () => {
    const user = userEvent.setup()
    renderRoutes(routes, '/login')

    await user.click(
      await screen.findByRole('button', { name: 'Se connecter' })
    )

    expect(
      await screen.findByText(
        'Indiquez votre adresse e-mail ou votre numéro de téléphone.'
      )
    ).toBeInTheDocument()
    expect(
      screen.getByText('Le mot de passe est obligatoire.')
    ).toBeInTheDocument()
  })

  it('signs in with email or phone and opens the dashboard', async () => {
    const user = userEvent.setup()
    const fetchMock = fakeApi({
      'POST /auth/login': () => jsonResponse(merchantSession()),
    })
    renderRoutes(routes, '/login')

    await user.type(
      await screen.findByLabelText('E-mail ou téléphone'),
      '98 123 456'
    )
    await user.type(screen.getByLabelText('Mot de passe'), 'Motdepasse1')
    await user.click(screen.getByRole('button', { name: 'Se connecter' }))

    expect(
      await screen.findByRole('heading', { name: 'Bonjour Amina Ben Ali' })
    ).toBeInTheDocument()
    const [, init] = callsTo(fetchMock, 'POST /auth/login')[0]
    expect(JSON.parse(String(init?.body))).toEqual({
      identifier: '98 123 456',
      password: 'Motdepasse1',
    })
  })

  it('shows the server message for wrong credentials', async () => {
    const user = userEvent.setup()
    fakeApi({
      'POST /auth/login': () =>
        problemResponse(401, {
          detail: 'Identifiant ou mot de passe incorrect.',
        }),
    })
    renderRoutes(routes, '/login')

    await user.type(
      await screen.findByLabelText('E-mail ou téléphone'),
      'a@mail.tn'
    )
    await user.type(screen.getByLabelText('Mot de passe'), 'Mauvais1')
    await user.click(screen.getByRole('button', { name: 'Se connecter' }))

    expect(await screen.findByRole('alert')).toHaveTextContent(
      'Identifiant ou mot de passe incorrect.'
    )
  })

  it('sends a visitor of a protected page to the login, then back to that page', async () => {
    const user = userEvent.setup()
    fakeApi({ 'POST /auth/login': () => jsonResponse(merchantSession()) })
    renderRoutes(routes, '/dashboard')

    await user.type(
      await screen.findByLabelText('E-mail ou téléphone'),
      'a@mail.tn'
    )
    await user.type(screen.getByLabelText('Mot de passe'), 'Motdepasse1')
    await user.click(screen.getByRole('button', { name: 'Se connecter' }))

    expect(
      await screen.findByRole('heading', { name: 'Bonjour Amina Ben Ali' })
    ).toBeInTheDocument()
  })

  it('tells the user when the session has expired', async () => {
    resetSessionForTests({ status: 'anonymous', reason: 'expired' })
    renderRoutes(routes, '/dashboard')

    expect(await screen.findByRole('status')).toHaveTextContent(
      'Votre session a expiré'
    )
  })
})

describe('route guards', () => {
  it('sends a signed-in merchant away from the login page', async () => {
    startSession(merchantSession())
    renderRoutes(routes, '/login')

    expect(
      await screen.findByRole('heading', { name: 'Bonjour Amina Ben Ali' })
    ).toBeInTheDocument()
  })

  it('sends the Super Admin to the platform admin area', async () => {
    startSession(superAdminSession())
    fakeApi({
      'GET /admin/stores': () =>
        jsonResponse({
          items: [],
          page: 1,
          pageSize: 20,
          total: 0,
          totalPages: 0,
        }),
    })
    renderRoutes(routes, '/dashboard')

    // The Super Admin area opens on the list of shops (Phase 6).
    expect(
      await screen.findByRole('heading', { name: 'Boutiques' })
    ).toBeInTheDocument()
    expect(
      screen.getByText('Administration de la plateforme')
    ).toBeInTheDocument()
  })

  it('keeps a merchant out of the platform admin area', async () => {
    startSession(merchantSession())
    renderRoutes(routes, '/admin')

    expect(
      await screen.findByRole('heading', { name: 'Bonjour Amina Ben Ali' })
    ).toBeInTheDocument()
  })

  it('signs out and returns to the login page', async () => {
    const user = userEvent.setup()
    startSession(merchantSession())
    const fetchMock = fakeApi({
      'POST /auth/logout': () => new Response(null, { status: 204 }),
    })
    renderRoutes(routes, '/dashboard')

    await user.click(
      await screen.findByRole('button', { name: 'Se déconnecter' })
    )

    expect(
      await screen.findByRole('heading', { name: 'Connexion' })
    ).toBeInTheDocument()
    expect(callsTo(fetchMock, 'POST /auth/logout')).toHaveLength(1)
  })
})

describe('password recovery', () => {
  it('offers the SMS code form after a request by phone', async () => {
    const user = userEvent.setup()
    fakeApi({
      'POST /auth/forgot-password': () =>
        jsonResponse({
          channel: 'Sms',
          message:
            'Si un compte correspond à ce numéro, un code vient de vous être envoyé.',
        }),
    })
    renderRoutes(routes, '/forgot-password')

    await user.type(
      await screen.findByLabelText('E-mail ou téléphone'),
      '98 123 456'
    )
    await user.click(screen.getByRole('button', { name: 'Envoyer' }))
    await user.click(
      await screen.findByRole('link', { name: 'Saisir le code' })
    )

    expect(await screen.findByLabelText('Téléphone')).toHaveValue('98 123 456')
  })

  it('changes the password with the emailed link', async () => {
    const user = userEvent.setup()
    const fetchMock = fakeApi({
      'POST /auth/reset-password': () => new Response(null, { status: 204 }),
    })
    renderRoutes(routes, '/reset-password?uid=user-1&token=abc%2B1')

    await user.type(
      await screen.findByLabelText('Nouveau mot de passe'),
      'Nouveau1mdp'
    )
    await user.type(
      screen.getByLabelText('Confirmer le mot de passe'),
      'Nouveau1mdp'
    )
    await user.click(
      screen.getByRole('button', { name: 'Enregistrer le mot de passe' })
    )

    expect(
      await screen.findByRole('heading', { name: 'Connexion' })
    ).toBeInTheDocument()
    const [, init] = callsTo(fetchMock, 'POST /auth/reset-password')[0]
    expect(JSON.parse(String(init?.body))).toEqual({
      userId: 'user-1',
      token: 'abc+1',
      newPassword: 'Nouveau1mdp',
      confirmPassword: 'Nouveau1mdp',
    })
  })

  it('checks the password rules before calling the server', async () => {
    const user = userEvent.setup()
    const fetchMock = fakeApi({})
    renderRoutes(routes, '/reset-password?uid=user-1&token=abc')

    await user.type(
      await screen.findByLabelText('Nouveau mot de passe'),
      'court'
    )
    await user.type(screen.getByLabelText('Confirmer le mot de passe'), 'autre')
    await user.click(
      screen.getByRole('button', { name: 'Enregistrer le mot de passe' })
    )

    expect(
      await screen.findByText(
        'Le mot de passe doit contenir au moins 8 caractères.'
      )
    ).toBeInTheDocument()
    expect(
      screen.getByText('Les mots de passe ne correspondent pas.')
    ).toBeInTheDocument()
    expect(fetchMock).not.toHaveBeenCalled()
  })

  it('explains an expired link and offers a new request', async () => {
    const user = userEvent.setup()
    fakeApi({
      'POST /auth/reset-password': () =>
        problemResponse(400, {
          errors: {
            token: [
              'Ce lien est invalide ou a expiré. Faites une nouvelle demande.',
            ],
          },
        }),
    })
    renderRoutes(routes, '/reset-password?uid=user-1&token=old')

    await user.type(
      await screen.findByLabelText('Nouveau mot de passe'),
      'Nouveau1mdp'
    )
    await user.type(
      screen.getByLabelText('Confirmer le mot de passe'),
      'Nouveau1mdp'
    )
    await user.click(
      screen.getByRole('button', { name: 'Enregistrer le mot de passe' })
    )

    expect(await screen.findByRole('alert')).toHaveTextContent(
      'Ce lien est invalide ou a expiré'
    )
    expect(
      screen.getByRole('link', { name: 'Nouvelle demande' })
    ).toHaveAttribute('href', '/forgot-password')
  })
})

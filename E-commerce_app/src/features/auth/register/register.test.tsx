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
import { merchantSession } from '@/test/auth-fixtures'
import { resetSessionForTests } from '../session/session'
import { suggestSubdomain } from './registration-flow'

const started = (resendInSeconds = 0) => ({
  registrationId: '6f1c2d3e-0000-4000-8000-000000000001',
  channel: 'Email',
  maskedDestination: 'a***@mail.tn',
  codeExpiresAt: new Date(Date.now() + 600_000).toISOString(),
  resendAvailableAt: new Date(
    Date.now() + resendInSeconds * 1000
  ).toISOString(),
})

const verified = {
  registrationTicket: 'ticket-secret',
  ticketExpiresAt: new Date(Date.now() + 1_800_000).toISOString(),
}

function bodyOf(
  fetchMock: ReturnType<typeof fakeApi>,
  route: string,
  index = 0
) {
  return JSON.parse(String(callsTo(fetchMock, route)[index][1]?.body))
}

beforeEach(() => resetSessionForTests({ status: 'anonymous' }))
afterEach(() => {
  vi.unstubAllGlobals()
  resetSessionForTests()
})

async function fillStep1(user: ReturnType<typeof userEvent.setup>) {
  await user.type(
    await screen.findByLabelText('Adresse e-mail'),
    'amina@mail.tn'
  )
  await user.type(screen.getByLabelText('Mot de passe'), 'Motdepasse1')
  await user.type(
    screen.getByLabelText('Confirmer le mot de passe'),
    'Motdepasse1'
  )
  await user.click(screen.getByRole('button', { name: 'Continuer' }))
}

async function typeCode(
  user: ReturnType<typeof userEvent.setup>,
  code: string
) {
  await user.click(await screen.findByLabelText('Chiffre 1 sur 6'))
  await user.paste(code)
}

describe('merchant sign-up', () => {
  it('goes through the 3 steps and opens the new shop dashboard', async () => {
    const user = userEvent.setup()
    const fetchMock = fakeApi({
      'POST /auth/register': () => jsonResponse(started()),
      'POST /auth/verify': () => jsonResponse(verified),
      'POST /auth/complete-registration': () => jsonResponse(merchantSession()),
    })
    renderRoutes(routes, '/register')

    expect(
      await screen.findByText('Étape 1 sur 3 — Informations du compte')
    ).toBeInTheDocument()
    await fillStep1(user)

    expect(
      await screen.findByText(/envoyé par e-mail à a\*\*\*@mail\.tn/)
    ).toBeInTheDocument()
    await typeCode(user, '123456')
    await user.click(screen.getByRole('button', { name: 'Vérifier le code' }))

    expect(
      await screen.findByText('Étape 3 sur 3 — Informations de la boutique')
    ).toBeInTheDocument()
    expect(screen.queryByLabelText(/rôle/i)).not.toBeInTheDocument() // no role dropdown
    await user.type(screen.getByLabelText('Nom complet'), 'Amina Ben Ali')
    await user.type(
      screen.getByLabelText('Nom de la boutique'),
      'Fashion Store'
    )
    expect(screen.getByLabelText('Sous-domaine')).toHaveValue('fashion-store')
    await user.click(screen.getByRole('button', { name: 'Créer mon compte' }))

    expect(
      await screen.findByRole('heading', { name: 'Bonjour Amina Ben Ali' })
    ).toBeInTheDocument()

    expect(bodyOf(fetchMock, 'POST /auth/register')).toEqual({
      email: 'amina@mail.tn',
      phone: null,
      password: 'Motdepasse1',
      confirmPassword: 'Motdepasse1',
    })
    expect(bodyOf(fetchMock, 'POST /auth/verify')).toEqual({
      registrationId: started().registrationId,
      code: '123456',
    })
    expect(bodyOf(fetchMock, 'POST /auth/complete-registration')).toEqual({
      registrationId: started().registrationId,
      registrationTicket: 'ticket-secret',
      fullName: 'Amina Ben Ali',
      storeName: 'Fashion Store',
      subdomain: 'fashion-store',
    })
  })

  it('sends the phone number when the SMS channel is chosen', async () => {
    const user = userEvent.setup()
    const fetchMock = fakeApi({
      'POST /auth/register': () =>
        jsonResponse({
          ...started(),
          channel: 'Sms',
          maskedDestination: '+216*****456',
        }),
    })
    renderRoutes(routes, '/register')

    await user.click(await screen.findByRole('radio', { name: 'SMS' }))
    await user.type(screen.getByLabelText('Téléphone'), '98 123 456')
    await user.type(screen.getByLabelText('Mot de passe'), 'Motdepasse1')
    await user.type(
      screen.getByLabelText('Confirmer le mot de passe'),
      'Motdepasse1'
    )
    await user.click(screen.getByRole('button', { name: 'Continuer' }))

    expect(
      await screen.findByText(/envoyé par SMS au \+216\*\*\*\*\*456/)
    ).toBeInTheDocument()
    expect(bodyOf(fetchMock, 'POST /auth/register')).toMatchObject({
      email: null,
      phone: '98 123 456',
    })
  })

  it('checks step 1 in French before calling the server', async () => {
    const user = userEvent.setup()
    const fetchMock = fakeApi({})
    renderRoutes(routes, '/register')

    await user.type(
      await screen.findByLabelText('Adresse e-mail'),
      'pas-un-email'
    )
    await user.type(screen.getByLabelText('Mot de passe'), 'motdepasse')
    await user.click(screen.getByRole('button', { name: 'Continuer' }))

    expect(
      await screen.findByText('Adresse e-mail invalide.')
    ).toBeInTheDocument()
    expect(
      screen.getByText('Le mot de passe doit contenir au moins une majuscule.')
    ).toBeInTheDocument()
    expect(fetchMock).not.toHaveBeenCalled()
  })

  it('shows the server error when the email already has an account', async () => {
    const user = userEvent.setup()
    fakeApi({
      'POST /auth/register': () =>
        problemResponse(400, {
          errors: {
            email: ['Un compte existe déjà avec cette adresse e-mail.'],
          },
        }),
    })
    renderRoutes(routes, '/register')

    await fillStep1(user)

    expect(
      await screen.findByText(
        'Un compte existe déjà avec cette adresse e-mail.'
      )
    ).toBeInTheDocument()
  })

  it('shows the remaining attempts after a wrong code and empties the boxes', async () => {
    const user = userEvent.setup()
    fakeApi({
      'POST /auth/register': () => jsonResponse(started(60)),
      'POST /auth/verify': () =>
        problemResponse(400, {
          errors: { code: ['Code incorrect. Il vous reste 4 essai(s).'] },
        }),
    })
    renderRoutes(routes, '/register')
    await fillStep1(user)

    await typeCode(user, '000000')
    await user.click(screen.getByRole('button', { name: 'Vérifier le code' }))

    expect(
      await screen.findByText('Code incorrect. Il vous reste 4 essai(s).')
    ).toBeInTheDocument()
    expect(screen.getByLabelText('Chiffre 1 sur 6')).toHaveValue('')
  })

  it('waits before offering a new code, then sends one', async () => {
    const user = userEvent.setup()
    const fetchMock = fakeApi({
      'POST /auth/register': () => jsonResponse(started(0)),
      'POST /auth/resend-code': () =>
        jsonResponse({
          codeExpiresAt: new Date(Date.now() + 600_000).toISOString(),
          resendAvailableAt: new Date(Date.now() + 60_000).toISOString(),
        }),
    })
    renderRoutes(routes, '/register')
    await fillStep1(user)

    await user.click(
      await screen.findByRole('button', { name: 'Renvoyer le code' })
    )

    expect(
      await screen.findByText(
        /Renvoyer le code dans 1:00|Renvoyer le code dans 0:5\d/
      )
    ).toBeInTheDocument()
    expect(
      screen.queryByRole('button', { name: 'Renvoyer le code' })
    ).not.toBeInTheDocument()
    expect(callsTo(fetchMock, 'POST /auth/resend-code')).toHaveLength(1)
  })

  it('shows a taken subdomain under its field', async () => {
    const user = userEvent.setup()
    fakeApi({
      'POST /auth/register': () => jsonResponse(started()),
      'POST /auth/verify': () => jsonResponse(verified),
      'POST /auth/complete-registration': () =>
        problemResponse(400, {
          errors: {
            subdomain: [
              'Ce sous-domaine est déjà utilisé. Choisissez-en un autre.',
            ],
          },
        }),
    })
    renderRoutes(routes, '/register')
    await fillStep1(user)
    await typeCode(user, '123456')
    await user.click(screen.getByRole('button', { name: 'Vérifier le code' }))

    await user.type(
      await screen.findByLabelText('Nom complet'),
      'Amina Ben Ali'
    )
    await user.type(screen.getByLabelText('Nom de la boutique'), 'Fashion')
    await user.click(screen.getByRole('button', { name: 'Créer mon compte' }))

    expect(
      await screen.findByText(
        'Ce sous-domaine est déjà utilisé. Choisissez-en un autre.'
      )
    ).toBeInTheDocument()
    expect(screen.getByLabelText('Sous-domaine')).toHaveAttribute(
      'aria-invalid',
      'true'
    )
  })

  it('sends a visitor who opens step 2 or 3 directly back to step 1', async () => {
    renderRoutes(routes, '/register/shop')

    expect(
      await screen.findByText('Étape 1 sur 3 — Informations du compte')
    ).toBeInTheDocument()
  })
})

describe('suggestSubdomain', () => {
  it('turns a shop name into a valid subdomain', () => {
    expect(suggestSubdomain('Café Élégance & Co')).toBe('cafe-elegance-co')
    expect(suggestSubdomain('  --Fashion Store--  ')).toBe('fashion-store')
  })
})

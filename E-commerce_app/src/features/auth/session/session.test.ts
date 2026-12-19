import { afterEach, describe, expect, it, vi } from 'vitest'
import { apiClient } from '@/lib/api-client'
import {
  callsTo,
  fakeApi,
  jsonResponse,
  problemResponse,
} from '@/test/fake-api'
import { merchantSession } from '@/test/auth-fixtures'
import {
  refreshSession,
  resetSessionForTests,
  restoreSession,
  sessionStore,
  startSession,
} from './session'

afterEach(() => {
  vi.unstubAllGlobals()
  resetSessionForTests()
})

describe('session', () => {
  it('restores the session from the refresh cookie at start-up', async () => {
    fakeApi({ 'POST /auth/refresh': () => jsonResponse(merchantSession()) })

    restoreSession()
    await vi.waitFor(() =>
      expect(sessionStore.getSnapshot().status).toBe('authenticated')
    )
  })

  it('becomes anonymous (without "expired") when there is no session at start-up', async () => {
    fakeApi({
      'POST /auth/refresh': () => problemResponse(401, { detail: 'x' }),
    })

    await refreshSession()

    expect(sessionStore.getSnapshot()).toEqual({
      status: 'anonymous',
      reason: undefined,
    })
  })

  it('sends only ONE refresh request when several are needed at the same time', async () => {
    const fetchMock = fakeApi({
      'POST /auth/refresh': () => jsonResponse(merchantSession()),
    })

    await Promise.all([refreshSession(), refreshSession(), refreshSession()])
    restoreSession()
    restoreSession()

    expect(callsTo(fetchMock, 'POST /auth/refresh')).toHaveLength(1)
  })

  it('refreshes an expired access token once and retries the call', async () => {
    startSession(merchantSession({ accessToken: 'old' }))
    const fetchMock = fakeApi({
      'POST /auth/refresh': () =>
        jsonResponse(merchantSession({ accessToken: 'new' })),
      'GET /account/me': ({ headers }) =>
        headers.get('Authorization') === 'Bearer new'
          ? jsonResponse({ ok: true })
          : problemResponse(401, {}),
    })

    await expect(apiClient.get('/account/me')).resolves.toEqual({ ok: true })
    expect(callsTo(fetchMock, 'POST /auth/refresh')).toHaveLength(1)
    expect(callsTo(fetchMock, 'GET /account/me')).toHaveLength(2)
  })

  it('marks the session as expired when the refresh token is no longer valid', async () => {
    startSession(merchantSession())
    fakeApi({
      'POST /auth/refresh': () => problemResponse(401, {}),
      'GET /store/members': () => problemResponse(401, {}),
    })

    await expect(apiClient.get('/store/members')).rejects.toMatchObject({
      status: 401,
    })
    expect(sessionStore.getSnapshot()).toEqual({
      status: 'anonymous',
      reason: 'expired',
    })
  })
})

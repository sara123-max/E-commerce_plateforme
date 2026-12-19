import { afterEach, describe, expect, it, vi } from 'vitest'
import {
  ApiError,
  apiClient,
  configureAuthentication,
  setAccessTokenProvider,
} from '@/lib/api-client'

function jsonResponse(body: unknown, status = 200) {
  return new Response(JSON.stringify(body), {
    status,
    headers: { 'Content-Type': 'application/json' },
  })
}

function mockFetch(response: Response | Error) {
  const fetchMock = vi.fn<typeof fetch>()
  if (response instanceof Error) {
    fetchMock.mockRejectedValue(response)
  } else {
    fetchMock.mockResolvedValue(response)
  }
  vi.stubGlobal('fetch', fetchMock)
  return fetchMock
}

/** Awaits a request that must fail and returns its ApiError (typed, unlike `catch((e) => e)`). */
async function captureApiError(promise: Promise<unknown>): Promise<ApiError> {
  try {
    await promise
  } catch (error) {
    if (error instanceof ApiError) {
      return error
    }
    throw error
  }
  throw new Error('The request was expected to fail')
}

afterEach(() => {
  vi.unstubAllGlobals()
  configureAuthentication({ getAccessToken: () => null })
  setAccessTokenProvider(() => null)
})

describe('apiClient', () => {
  it('calls the configured API base URL and returns the JSON body', async () => {
    const fetchMock = mockFetch(jsonResponse({ id: 1, name: 'Fashion' }))

    const result = await apiClient.get<{ id: number; name: string }>(
      '/stores/1'
    )

    expect(result).toEqual({ id: 1, name: 'Fashion' })
    const [url, init] = fetchMock.mock.calls[0]
    expect(url).toBe('http://api.test/api/v1/stores/1')
    expect(init?.method).toBe('GET')
    expect(init?.credentials).toBe('include')
  })

  it('sends the body as JSON', async () => {
    const fetchMock = mockFetch(jsonResponse({ ok: true }, 201))

    await apiClient.post('/auth/login', { email: 'a@b.tn' })

    const init = fetchMock.mock.calls[0][1]
    expect(init?.body).toBe(JSON.stringify({ email: 'a@b.tn' }))
    expect(new Headers(init?.headers).get('Content-Type')).toBe(
      'application/json'
    )
  })

  it('sends files as multipart form data, without forcing a Content-Type', async () => {
    const fetchMock = mockFetch(jsonResponse({ id: 1 }, 201))
    const form = new FormData()
    form.append('file', new Blob(['x'], { type: 'image/png' }), 'a.png')

    await apiClient.post('/products/1/images', form)

    const [, init] = fetchMock.mock.calls[0]
    expect(init?.body).toBe(form)
    expect(new Headers(init?.headers).has('Content-Type')).toBe(false)
  })

  it('adds the access token when one is available', async () => {
    const fetchMock = mockFetch(jsonResponse({}))
    setAccessTokenProvider(() => 'token-123')

    await apiClient.get('/account/me')

    const headers = new Headers(fetchMock.mock.calls[0][1]?.headers)
    expect(headers.get('Authorization')).toBe('Bearer token-123')
  })

  it('does not send an Authorization header without a token', async () => {
    const fetchMock = mockFetch(jsonResponse({}))

    await apiClient.get('/plans')

    const headers = new Headers(fetchMock.mock.calls[0][1]?.headers)
    expect(headers.has('Authorization')).toBe(false)
  })

  it('turns a ProblemDetails response into an ApiError with field errors', async () => {
    mockFetch(
      jsonResponse(
        {
          title: 'One or more validation errors occurred.',
          status: 400,
          errors: { Email: ["L'e-mail est invalide."] },
        },
        400
      )
    )

    const error = await captureApiError(apiClient.post('/auth/register', {}))

    expect(error.status).toBe(400)
    expect(error.fieldErrors).toEqual({ Email: ["L'e-mail est invalide."] })
  })

  it('reports an unreachable server with status 0 and a French message', async () => {
    mockFetch(new TypeError('Failed to fetch'))

    const error = await captureApiError(apiClient.get('/plans'))

    expect(error.status).toBe(0)
    expect(error.message).toContain('Impossible de contacter le serveur')
  })

  it('shows a French message when the server limits the attempts (429)', async () => {
    mockFetch(new Response(null, { status: 429 }))

    const error = await captureApiError(apiClient.post('/auth/login', {}))

    expect(error.status).toBe(429)
    expect(error.message).toContain('Trop de tentatives')
  })

  it('uses the first French validation message instead of the English title', async () => {
    mockFetch(
      jsonResponse(
        {
          title: 'One or more validation errors occurred.',
          errors: { code: ['Le code doit contenir 6 chiffres.'] },
        },
        400
      )
    )

    const error = await captureApiError(apiClient.post('/auth/verify', {}))

    expect(error.message).toBe('Le code doit contenir 6 chiffres.')
  })

  it('does not try to refresh after a 401 when no token was sent', async () => {
    const refresh = vi.fn(async () => 'new-token')
    configureAuthentication({
      getAccessToken: () => null,
      refreshAccessToken: refresh,
    })
    mockFetch(jsonResponse({ title: 'Unauthorized' }, 401))

    await captureApiError(apiClient.get('/account/me'))

    expect(refresh).not.toHaveBeenCalled()
  })

  it('never refreshes for authentication endpoints (no loops)', async () => {
    const refresh = vi.fn(async () => 'new-token')
    configureAuthentication({
      getAccessToken: () => 'old',
      refreshAccessToken: refresh,
    })
    mockFetch(jsonResponse({ detail: 'Session expirée.' }, 401))

    await captureApiError(
      apiClient.post('/auth/refresh', undefined, { skipAuthRefresh: true })
    )

    expect(refresh).not.toHaveBeenCalled()
  })

  it('returns undefined for 204 No Content', async () => {
    mockFetch(new Response(null, { status: 204 }))

    await expect(apiClient.delete('/sessions/1')).resolves.toBeUndefined()
  })
})

describe('apiClient.getFile', () => {
  it('downloads a file with the session token and refreshes an expired one once', async () => {
    const fetchMock = vi
      .fn<typeof fetch>()
      .mockResolvedValueOnce(new Response(null, { status: 401 }))
      .mockResolvedValueOnce(
        new Response('%PDF-1.7', {
          status: 200,
          headers: { 'Content-Type': 'application/pdf' },
        })
      )
    vi.stubGlobal('fetch', fetchMock)
    configureAuthentication({
      getAccessToken: () => 'old-token',
      refreshAccessToken: async () => 'new-token',
    })

    const file = await apiClient.getFile('/orders/1001/receipt')

    expect(file.type).toBe('application/pdf')
    expect(await file.text()).toBe('%PDF-1.7')
    expect(fetchMock).toHaveBeenCalledTimes(2)
    const retried = new Headers(fetchMock.mock.calls[1][1]?.headers)
    expect(retried.get('Authorization')).toBe('Bearer new-token')
    expect(retried.get('Accept')).toBe('*/*')
  })

  it('turns an error answer into an ApiError with the French message', async () => {
    mockFetch(
      new Response(JSON.stringify({ status: 403, detail: 'Accès refusé.' }), {
        status: 403,
        headers: { 'Content-Type': 'application/problem+json' },
      })
    )

    const error = await captureApiError(
      apiClient.getFile('/orders/1001/receipt')
    )

    expect(error.status).toBe(403)
    expect(error.message).toBe('Accès refusé.')
  })
})

import { env } from '@/lib/env'
import type { ProblemDetails } from '@/types/api'

/** Error raised for every failed API call. `status` is 0 when the server could not be reached. */
export class ApiError extends Error {
  readonly status: number
  readonly problem?: ProblemDetails

  constructor(status: number, message: string, problem?: ProblemDetails) {
    super(message)
    this.name = 'ApiError'
    this.status = status
    this.problem = problem
  }

  /** Validation messages per field (empty when the error is not a validation error). */
  get fieldErrors(): Record<string, string[]> {
    return this.problem?.errors ?? {}
  }
}

type AccessTokenProvider = () => string | null

export interface AuthHooks {
  /** The current access token (kept in memory only, never in localStorage). */
  getAccessToken: AccessTokenProvider
  /**
   * Gets a new access token from the HttpOnly refresh cookie. Resolves to null when the
   * session is over. Must be single-flight (one refresh at a time): see features/auth/session.
   */
  refreshAccessToken?: () => Promise<string | null>
}

interface RequestOptions {
  body?: unknown
  signal?: AbortSignal
  headers?: HeadersInit
  /** Authentication endpoints: a 401 is an answer, never a reason to refresh (no loops). */
  skipAuthRefresh?: boolean
  /**
   * Sent WITHOUT the session's access token, for public pages that must not be tied to the shop the visitor
   * may be signed in to (e.g. an invitation link of another shop).
   */
  anonymous?: boolean
}

const NETWORK_ERROR_MESSAGE =
  'Impossible de contacter le serveur. Vérifiez votre connexion et réessayez.'
const GENERIC_ERROR_MESSAGE =
  'Une erreur inattendue est survenue. Veuillez réessayer.'
const TOO_MANY_REQUESTS_MESSAGE =
  'Trop de tentatives. Patientez une minute puis réessayez.'

function buildUrl(baseUrl: string, path: string) {
  return `${baseUrl}${path.startsWith('/') ? path : `/${path}`}`
}

async function toApiError(response: Response): Promise<ApiError> {
  let problem: ProblemDetails | undefined

  if (response.headers.get('content-type')?.includes('json')) {
    try {
      problem = (await response.json()) as ProblemDetails
    } catch {
      problem = undefined
    }
  }

  const message =
    response.status === 429
      ? TOO_MANY_REQUESTS_MESSAGE
      : (problem?.detail ?? firstFieldError(problem) ?? GENERIC_ERROR_MESSAGE)
  return new ApiError(response.status, message, problem)
}

/** Validation responses carry an English title; their French messages are in `errors`. */
function firstFieldError(problem?: ProblemDetails): string | undefined {
  const messages = Object.values(problem?.errors ?? {}).flat()
  return messages[0] ?? problem?.title
}

async function send(
  baseUrl: string,
  method: string,
  path: string,
  options: RequestOptions,
  token: string | null,
  accept = 'application/json'
): Promise<Response> {
  const headers = new Headers(options.headers)
  headers.set('Accept', accept)

  let body: BodyInit | undefined
  if (options.body instanceof FormData) {
    // File upload: the browser sets the multipart Content-Type (with its boundary) itself.
    body = options.body
  } else if (options.body !== undefined) {
    headers.set('Content-Type', 'application/json')
    body = JSON.stringify(options.body)
  }

  if (token) {
    headers.set('Authorization', `Bearer ${token}`)
  }

  try {
    return await fetch(buildUrl(baseUrl, path), {
      method,
      headers,
      body,
      signal: options.signal,
      // Sends/receives cookies (the HttpOnly refresh-token cookie).
      credentials: 'include',
    })
  } catch (error) {
    if (error instanceof DOMException && error.name === 'AbortError') {
      throw error
    }
    throw new ApiError(0, NETWORK_ERROR_MESSAGE)
  }
}

/**
 * Creates a typed HTTP client for one API address. The merchant / platform app uses `apiClient`
 * (VITE_API_BASE_URL); a storefront uses its own client on the shop's address (phase 4), with the
 * customer's session instead of the merchant's.
 */
export function createApiClient(getBaseUrl: () => string) {
  let auth: AuthHooks = { getAccessToken: () => null }

  /** Sends the call; on an expired token, refreshes once and retries once. Throws ApiError on failure. */
  async function fetchOk(
    method: string,
    path: string,
    options: RequestOptions,
    accept?: string
  ): Promise<Response> {
    const baseUrl = getBaseUrl()
    const token = options.anonymous ? null : auth.getAccessToken()
    let response = await send(baseUrl, method, path, options, token, accept)

    // Expired access token: one refresh, one retry. Only for calls that carried a token,
    // so an anonymous visitor never triggers a refresh.
    if (
      response.status === 401 &&
      token &&
      !options.skipAuthRefresh &&
      auth.refreshAccessToken
    ) {
      const newToken = await auth.refreshAccessToken()
      if (newToken) {
        response = await send(baseUrl, method, path, options, newToken, accept)
      }
    }

    if (!response.ok) {
      throw await toApiError(response)
    }
    return response
  }

  async function request<T>(
    method: string,
    path: string,
    options: RequestOptions = {}
  ): Promise<T> {
    const response = await fetchOk(method, path, options)

    if (
      response.status === 204 ||
      !response.headers.get('content-type')?.includes('json')
    ) {
      return undefined as T
    }

    return (await response.json()) as T
  }

  return {
    client: {
      get: <T>(path: string, options?: Omit<RequestOptions, 'body'>) =>
        request<T>('GET', path, options),
      post: <T>(path: string, body?: unknown, options?: RequestOptions) =>
        request<T>('POST', path, { ...options, body }),
      put: <T>(path: string, body?: unknown, options?: RequestOptions) =>
        request<T>('PUT', path, { ...options, body }),
      patch: <T>(path: string, body?: unknown, options?: RequestOptions) =>
        request<T>('PATCH', path, { ...options, body }),
      delete: <T>(path: string, options?: Omit<RequestOptions, 'body'>) =>
        request<T>('DELETE', path, options),
      /** Downloads a file (e.g. a PDF) with the same session and error handling as the JSON calls. */
      getFile: async (
        path: string,
        options?: Omit<RequestOptions, 'body'>
      ): Promise<Blob> =>
        (await fetchOk('GET', path, options ?? {}, '*/*')).blob(),
    },
    /**
     * Connects a session layer: token provider + refresh. When a call made WITH a token gets
     * a 401 (token expired), the client refreshes once and retries the call once.
     */
    configureAuthentication(hooks: AuthHooks) {
      auth = hooks
    },
    /** Lets the authentication layer supply the current access token. */
    setAccessTokenProvider(provider: AccessTokenProvider) {
      auth = { ...auth, getAccessToken: provider }
    },
  }
}

export type ApiClient = ReturnType<typeof createApiClient>['client']

const platformApi = createApiClient(() => env.apiBaseUrl)

/** Typed HTTP client for the TuniShop API (merchant dashboard, platform). Paths are relative to VITE_API_BASE_URL. */
export const apiClient: ApiClient = platformApi.client

/** Connects the merchant session (see features/auth/session). */
export const configureAuthentication = platformApi.configureAuthentication

/** Lets the authentication layer supply the current access token. */
export const setAccessTokenProvider = platformApi.setAccessTokenProvider

import { vi } from 'vitest'

/** JSON response helper. */
export function jsonResponse(body: unknown, status = 200) {
  return new Response(JSON.stringify(body), {
    status,
    headers: { 'Content-Type': 'application/json' },
  })
}

/** ProblemDetails error response, as sent by the API. */
export function problemResponse(
  status: number,
  problem: {
    detail?: string
    title?: string
    errors?: Record<string, string[]>
    /** Phase 6 403 reason ("store_suspended", "subscription_inactive"). */
    code?: string
  }
) {
  return jsonResponse({ status, ...problem }, status)
}

type Handler = (request: {
  body: unknown
  headers: Headers
  /** The full address, to read query parameters (?status=…). */
  url: URL
}) => Response

/**
 * Fake API: routes "METHOD /path" (path after /api/v1) to handlers. Unknown routes answer 404,
 * so a test fails loudly when the page calls something unexpected.
 */
export function fakeApi(routes: Record<string, Handler>) {
  const fetchMock = vi.fn<typeof fetch>(async (input, init) => {
    const url = new URL(String(input))
    const path = url.pathname.replace(/^\/api\/v1/, '')
    const key = `${init?.method ?? 'GET'} ${path}`
    const handler = routes[key]
    if (!handler) {
      return problemResponse(404, { title: `No fake route for ${key}` })
    }
    const body =
      typeof init?.body === 'string'
        ? (JSON.parse(init.body) as unknown)
        : undefined
    return handler({ body, headers: new Headers(init?.headers), url })
  })
  vi.stubGlobal('fetch', fetchMock)
  return fetchMock
}

/** Calls made to one route ("POST /auth/login"). */
export function callsTo(fetchMock: ReturnType<typeof fakeApi>, route: string) {
  const [method, path] = route.split(' ')
  return fetchMock.mock.calls.filter(
    ([input, init]) =>
      (init?.method ?? 'GET') === method &&
      new URL(String(input)).pathname === `/api/v1${path}`
  )
}

/** A PDF answer, as the receipt endpoints send it. */
export function pdfResponse() {
  // A text body: jsdom's Blob cannot be the body of Node's Response.
  return new Response('%PDF-1.7 test', {
    status: 200,
    headers: { 'Content-Type': 'application/pdf' },
  })
}

/**
 * Lets a test check a file download: jsdom has no object URLs and does not follow links.
 * Returns the mocks; restore them with vi.restoreAllMocks().
 */
export function captureDownloads() {
  const createObjectURL = vi.fn((file: Blob) => `blob:${file.type}`)
  const revokeObjectURL = vi.fn()
  Object.assign(URL, { createObjectURL, revokeObjectURL })
  const names: string[] = []
  const click = vi
    .spyOn(HTMLAnchorElement.prototype, 'click')
    .mockImplementation(function (this: HTMLAnchorElement) {
      names.push(this.download)
    })
  return { createObjectURL, click, names }
}

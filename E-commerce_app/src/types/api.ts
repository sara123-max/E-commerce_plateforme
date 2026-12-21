/**
 * Error body returned by the API (RFC 9457 ProblemDetails, produced by ASP.NET Core).
 * Validation errors list messages per field in `errors`.
 */
export interface ProblemDetails {
  type?: string
  title?: string
  status?: number
  detail?: string
  instance?: string
  errors?: Record<string, string[]>
  /**
   * Machine-readable reason of some 403 answers (Phase 6): "store_suspended" (the platform suspended the shop) or
   * "subscription_inactive" (trial / subscription over: read-only).
   */
  code?: string
}

/** One page of a list (backend PagedResult): page starts at 1. */
export interface PagedResult<T> {
  items: T[]
  page: number
  pageSize: number
  total: number
  totalPages: number
}

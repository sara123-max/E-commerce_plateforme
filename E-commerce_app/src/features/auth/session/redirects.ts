import type { AuthSession } from '../api/types'

/** Where a signed-in user lands: the platform admin area or their shop's dashboard. */
export function homePathFor(session: AuthSession) {
  return session.user.isSuperAdmin && !session.store ? '/admin' : '/dashboard'
}

/**
 * Only same-site paths are accepted as "go back to" targets (no open redirect:
 * "//evil.com" or "https://..." are refused).
 */
export function safeReturnPath(path: unknown): string | null {
  return typeof path === 'string' &&
    path.startsWith('/') &&
    !path.startsWith('//') &&
    !path.startsWith('/\\')
    ? path
    : null
}

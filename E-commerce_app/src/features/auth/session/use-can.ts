import type { Permission } from '@/lib/permissions'
import { useSession } from './use-session'

/** True when the signed-in member's role has this permission in the current shop (UI only). */
export function useCan(permission: Permission) {
  const session = useSession()
  return (
    session.status === 'authenticated' &&
    (session.session.store?.permissions.includes(permission) ?? false)
  )
}

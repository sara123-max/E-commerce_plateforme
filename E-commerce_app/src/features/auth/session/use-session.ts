import { useSyncExternalStore } from 'react'
import { sessionStore } from './session'

/** Current session state (re-renders when it changes). */
export function useSession() {
  return useSyncExternalStore(sessionStore.subscribe, sessionStore.getSnapshot)
}

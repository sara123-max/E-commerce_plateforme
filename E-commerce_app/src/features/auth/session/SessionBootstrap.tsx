import { useEffect } from 'react'
import { restoreSession } from './session'

/** Restores the session once when the app starts (safe under React StrictMode). */
export function SessionBootstrap() {
  useEffect(() => {
    restoreSession()
  }, [])

  return null
}

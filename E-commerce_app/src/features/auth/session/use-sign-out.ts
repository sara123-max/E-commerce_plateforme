import { useState } from 'react'
import { useQueryClient } from '@tanstack/react-query'
import { toast } from 'sonner'
import { endSession } from './session'

/** Logout: closes the session on the server, forgets cached data; the guard then opens the login page. */
export function useSignOut() {
  const queryClient = useQueryClient()
  const [pending, setPending] = useState(false)

  async function signOut() {
    setPending(true)
    await endSession()
    // Data of this account must not be shown to the next person using the browser.
    queryClient.clear()
    toast.success('Vous êtes déconnecté.')
  }

  return { signOut, pending }
}

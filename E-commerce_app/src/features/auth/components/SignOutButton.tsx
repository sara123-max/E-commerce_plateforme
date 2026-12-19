import { LogOut } from 'lucide-react'
import { Button } from '@/components/ui/button'
import { useSignOut } from '../session/use-sign-out'

/** Logout button (platform admin area). The dashboard has its own in the sidebar. */
export function SignOutButton() {
  const { signOut, pending } = useSignOut()

  return (
    <Button variant="outline" size="lg" onClick={signOut} disabled={pending}>
      <LogOut aria-hidden />
      Se déconnecter
    </Button>
  )
}

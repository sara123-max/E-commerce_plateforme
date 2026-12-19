import { useOutletContext } from 'react-router'
import type {
  RegistrationStarted,
  RegistrationVerified,
  VerificationChannel,
} from '../api/types'

/** What the user typed in step 1 (to refill it on "Retour"). Passwords are never kept. */
export interface ContactChoice {
  channel: VerificationChannel
  email: string
  phone: string
}

/**
 * State shared by the 3 sign-up steps, kept IN MEMORY only: the step-3 ticket is a secret,
 * so it is never written to storage or to the URL. A page reload starts again at step 1
 * (the server resumes the same sign-up when the same contact is entered again).
 */
export interface RegistrationFlow {
  contact: ContactChoice | null
  started: RegistrationStarted | null
  verified: RegistrationVerified | null
  setContact: (contact: ContactChoice) => void
  setStarted: (started: RegistrationStarted | null) => void
  setVerified: (verified: RegistrationVerified | null) => void
}

export function useRegistrationFlow() {
  return useOutletContext<RegistrationFlow>()
}

/** "fashion store" / "Café Élégance" → "fashion-store" / "cafe-elegance" (same rules as the server). */
export function suggestSubdomain(storeName: string) {
  return storeName
    .normalize('NFD')
    .replace(/[\u0300-\u036f]/g, '')
    .toLowerCase()
    .replace(/[^a-z0-9]+/g, '-')
    .replace(/^-+|-+$/g, '')
    .slice(0, 63)
    .replace(/-+$/g, '')
}

/** Public domain shown after the subdomain (Figma). */
export const PLATFORM_DOMAIN = 'tunishop.com'

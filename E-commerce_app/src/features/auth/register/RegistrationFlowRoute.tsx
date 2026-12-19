import { useState } from 'react'
import { Outlet } from 'react-router'
import type { RegistrationStarted, RegistrationVerified } from '../api/types'
import type { ContactChoice, RegistrationFlow } from './registration-flow'

/** Parent route of /register, /register/verify and /register/shop. */
export function RegistrationFlowRoute() {
  const [contact, setContact] = useState<ContactChoice | null>(null)
  const [started, setStarted] = useState<RegistrationStarted | null>(null)
  const [verified, setVerified] = useState<RegistrationVerified | null>(null)

  const flow: RegistrationFlow = {
    contact,
    started,
    verified,
    setContact,
    setStarted,
    setVerified,
  }

  return <Outlet context={flow} />
}

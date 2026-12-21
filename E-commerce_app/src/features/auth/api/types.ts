/** Types of the authentication API (mirror the backend DTOs, JSON in camelCase, enums as text). */

export type VerificationChannel = 'Email' | 'Sms'

export type UserKind = 'Staff' | 'Customer' | 'PlatformAdmin'

export type StoreRole =
  | 'Owner'
  | 'Administrator'
  | 'ProductManager'
  | 'OrderManager'
  | 'CustomerService'

export interface CurrentUser {
  id: string
  fullName: string
  email: string | null
  phone: string | null
  kind: UserKind
  isSuperAdmin: boolean
}

/** The shop of the session. Permissions are computed by the server; the UI only uses them to hide buttons. */
export interface CurrentStore {
  id: number
  name: string
  subdomain: string
  role: StoreRole | null
  permissions: string[]
  /** The Super Admin works in this shop through a support access (D19). */
  isPlatformAccess: boolean
}

/** One shop of the signed-in staff account (GET /account/memberships). */
export interface Membership {
  storeId: number
  storeName: string
  subdomain: string
  role: StoreRole
  status: 'Invited' | 'Active' | 'Disabled'
  isCurrent: boolean
}

/** Body of login / refresh / complete-registration. The refresh token is NOT here (HttpOnly cookie). */
export interface AuthSession {
  accessToken: string
  accessTokenExpiresAt: string
  user: CurrentUser
  store: CurrentStore | null
}

/** Sign-up step 1 answer: where the code went and when a new one can be asked. */
export interface RegistrationStarted {
  registrationId: string
  channel: VerificationChannel
  maskedDestination: string
  codeExpiresAt: string
  resendAvailableAt: string
}

/** Sign-up step 2 answer: single-use ticket for step 3 (kept in memory only). */
export interface RegistrationVerified {
  registrationTicket: string
  ticketExpiresAt: string
}

export interface CodeResent {
  codeExpiresAt: string
  resendAvailableAt: string
}

export interface ForgotPasswordResponse {
  channel: VerificationChannel
  message: string
}

export const roleLabels: Record<StoreRole, string> = {
  Owner: 'Propriétaire',
  Administrator: 'Administrateur',
  ProductManager: 'Gestionnaire produits',
  OrderManager: 'Gestionnaire commandes',
  CustomerService: 'Service client',
}

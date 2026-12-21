import { apiClient } from '@/lib/api-client'
import type {
  AuthSession,
  CodeResent,
  ForgotPasswordResponse,
  Membership,
  RegistrationStarted,
  RegistrationVerified,
} from './types'

/** Auth endpoints answer 401 themselves: the client must never try to refresh on them. */
const noRefresh = { skipAuthRefresh: true } as const

export const authApi = {
  /** Sign-up step 1: email OR phone + password. No account is created yet (D18). */
  register: (body: {
    email: string | null
    phone: string | null
    password: string
    confirmPassword: string
  }) => apiClient.post<RegistrationStarted>('/auth/register', body, noRefresh),

  /** Sign-up step 2: the 6-digit code. */
  verify: (registrationId: string, code: string) =>
    apiClient.post<RegistrationVerified>(
      '/auth/verify',
      { registrationId, code },
      noRefresh
    ),

  resendCode: (registrationId: string) =>
    apiClient.post<CodeResent>(
      '/auth/resend-code',
      { registrationId },
      noRefresh
    ),

  /** Sign-up step 3: creates the account, the shop (Owner) and the 14-day trial, and signs in. */
  completeRegistration: (body: {
    registrationId: string
    registrationTicket: string
    fullName: string
    storeName: string
    subdomain: string
  }) =>
    apiClient.post<AuthSession>('/auth/complete-registration', body, noRefresh),

  login: (identifier: string, password: string) =>
    apiClient.post<AuthSession>(
      '/auth/login',
      { identifier, password },
      noRefresh
    ),

  /** Uses the HttpOnly refresh cookie (sent by the browser); rotates it. */
  refresh: () =>
    apiClient.post<AuthSession>('/auth/refresh', undefined, noRefresh),

  logout: () => apiClient.post<void>('/auth/logout', undefined, noRefresh),

  /** Every shop of the signed-in staff account. */
  memberships: () => apiClient.get<Membership[]>('/account/memberships'),

  /**
   * Opens another shop of the account (D52): the server checks the active membership, rotates the refresh cookie
   * into that shop and returns the new session.
   */
  switchStore: (storeId: number) =>
    apiClient.post<AuthSession>('/auth/switch-store', { storeId }),

  forgotPassword: (identifier: string) =>
    apiClient.post<ForgotPasswordResponse>(
      '/auth/forgot-password',
      { identifier },
      noRefresh
    ),

  resetPassword: (body: {
    userId: string
    token: string
    newPassword: string
    confirmPassword: string
  }) => apiClient.post<void>('/auth/reset-password', body, noRefresh),

  resetPasswordWithCode: (body: {
    phone: string
    code: string
    newPassword: string
    confirmPassword: string
  }) => apiClient.post<void>('/auth/reset-password-with-code', body, noRefresh),
}

import { storefrontClient } from '../api/client'

/** Customer account of this shop (API: /api/v1/storefront/auth and /account). */

export type VerificationChannel = 'Email' | 'Sms'

export interface CustomerProfile {
  fullName: string
  email: string | null
  phone: string | null
}

/** Login answer. The refresh token is NOT here: it is an HttpOnly cookie on the shop's address. */
export interface CustomerSession {
  accessToken: string
  accessTokenExpiresAt: string
  customer: CustomerProfile
}

export interface CustomerSignUpStarted {
  registrationId: string
  channel: VerificationChannel
  maskedDestination: string
  codeExpiresAt: string
  resendAvailableAt: string
}

export interface CustomerCodeResent {
  codeExpiresAt: string
  resendAvailableAt: string
}

export interface CustomerForgotPasswordResponse {
  channel: VerificationChannel
  message: string
}

export interface CustomerSignUpInput {
  fullName: string
  email?: string
  phone?: string
  password: string
  confirmPassword: string
}

// A 401 from these endpoints is an answer (wrong password, expired session), never a reason to refresh.
const auth = { skipAuthRefresh: true }

export const customerApi = {
  register: (input: CustomerSignUpInput) =>
    storefrontClient.post<CustomerSignUpStarted>(
      '/storefront/auth/register',
      input,
      auth
    ),
  verify: (registrationId: string, code: string) =>
    storefrontClient.post<CustomerSession>(
      '/storefront/auth/verify',
      { registrationId, code },
      auth
    ),
  resendCode: (registrationId: string) =>
    storefrontClient.post<CustomerCodeResent>(
      '/storefront/auth/resend-code',
      { registrationId },
      auth
    ),
  login: (identifier: string, password: string) =>
    storefrontClient.post<CustomerSession>(
      '/storefront/auth/login',
      { identifier, password },
      auth
    ),
  refresh: () =>
    storefrontClient.post<CustomerSession>(
      '/storefront/auth/refresh',
      undefined,
      auth
    ),
  logout: () =>
    storefrontClient.post<void>('/storefront/auth/logout', undefined, auth),
  forgotPassword: (identifier: string) =>
    storefrontClient.post<CustomerForgotPasswordResponse>(
      '/storefront/auth/forgot-password',
      { identifier },
      auth
    ),
  /** Changes the name only: the email / phone used to log in cannot be changed (yet). */
  updateProfile: (fullName: string) =>
    storefrontClient.put<CustomerProfile>('/storefront/account/me', {
      fullName,
    }),
  resetPassword: (input: {
    identifier: string
    code: string
    newPassword: string
    confirmPassword: string
  }) =>
    storefrontClient.post<void>('/storefront/auth/reset-password', input, auth),
}

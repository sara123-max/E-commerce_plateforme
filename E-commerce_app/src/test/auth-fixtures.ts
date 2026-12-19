import type { AuthSession } from '@/features/auth/api/types'

export function merchantSession(
  overrides: Partial<AuthSession> = {}
): AuthSession {
  return {
    accessToken: 'access-1',
    accessTokenExpiresAt: '2030-01-01T00:00:00Z',
    user: {
      id: 'user-1',
      fullName: 'Amina Ben Ali',
      email: 'amina@mail.tn',
      phone: null,
      kind: 'Staff',
      isSuperAdmin: false,
    },
    store: {
      id: 7,
      name: 'Fashion Store',
      subdomain: 'fashion',
      role: 'Owner',
      permissions: ['members.manage'],
      isPlatformAccess: false,
    },
    ...overrides,
  }
}

export function superAdminSession(): AuthSession {
  return merchantSession({
    user: {
      id: 'admin-1',
      fullName: 'Admin TuniShop',
      email: 'admin@tunishop.tn',
      phone: null,
      kind: 'PlatformAdmin',
      isSuperAdmin: true,
    },
    store: null,
  })
}

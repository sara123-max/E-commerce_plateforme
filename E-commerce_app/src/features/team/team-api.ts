import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { apiClient } from '@/lib/api-client'
import type {
  AuthSession,
  StoreRole,
  VerificationChannel,
} from '@/features/auth/api/types'

export type MemberStatus = 'Invited' | 'Active' | 'Disabled'
export type InvitationStatus = 'Pending' | 'Accepted' | 'Revoked' | 'Expired'

export interface TeamSeats {
  /** Owner + active members + pending invitations not yet expired (D53). */
  used: number
  /** null: unlimited (or no running subscription). */
  max: number | null
  available: number | null
}

export interface TeamMember {
  userId: string
  fullName: string
  email: string | null
  phone: string | null
  role: StoreRole
  status: MemberStatus
  invitedAt: string | null
  joinedAt: string | null
  isCurrentUser: boolean
  /** The server says whether the signed-in user may disable / remove this member (D52). */
  canManage: boolean
}

export interface TeamInvitation {
  id: number
  channel: VerificationChannel
  contact: string
  role: StoreRole
  /** Pending, or Expired once the 7 days are over. */
  status: InvitationStatus
  invitedAt: string
  expiresAt: string
  lastSentAt: string
  sendCount: number
  resendAvailableAt: string
  canManage: boolean
}

export interface Team {
  seats: TeamSeats
  members: TeamMember[]
  invitations: TeamInvitation[]
}

/** What the invitation page shows before accepting. */
export interface InvitationPreview {
  storeName: string
  role: StoreRole
  channel: VerificationChannel
  /** Masked ("s***@mail.tn"). */
  contact: string
  expiresAt: string
  /** An account already uses the contact: only its password is asked. */
  hasAccount: boolean
}

/** Same limit as the server (StaffInvitationPolicy). */
export const MAX_INVITATION_SENDS = 5

export const teamApi = {
  get: () => apiClient.get<Team>('/store/team'),
  invite: (body: { contact: string; role: StoreRole }) =>
    apiClient.post<TeamInvitation>('/store/team/invitations', body),
  resend: (id: number) =>
    apiClient.post<TeamInvitation>(`/store/team/invitations/${id}/resend`),
  revoke: (id: number) =>
    apiClient.delete<void>(`/store/team/invitations/${id}`),
  disable: (userId: string) =>
    apiClient.post<void>(
      `/store/members/${encodeURIComponent(userId)}/disable`
    ),
  enable: (userId: string) =>
    apiClient.post<void>(`/store/members/${encodeURIComponent(userId)}/enable`),
  remove: (userId: string) =>
    apiClient.delete<void>(`/store/members/${encodeURIComponent(userId)}`),

  // Public invitation page: never with the session of another shop, never a refresh on 401.
  lookup: (token: string) =>
    apiClient.post<InvitationPreview>(
      '/auth/invitations/lookup',
      { token },
      { anonymous: true, skipAuthRefresh: true }
    ),
  accept: (body: {
    token: string
    fullName: string | null
    password: string
  }) =>
    apiClient.post<AuthSession>('/auth/invitations/accept', body, {
      anonymous: true,
      skipAuthRefresh: true,
    }),
}

const teamKey = ['team'] as const

export function useTeam() {
  return useQuery({ queryKey: teamKey, queryFn: teamApi.get })
}

export function useTeamMutations() {
  const queryClient = useQueryClient()
  const refresh = () => queryClient.invalidateQueries({ queryKey: teamKey })
  return {
    invite: useMutation({ mutationFn: teamApi.invite, onSuccess: refresh }),
    resend: useMutation({ mutationFn: teamApi.resend, onSuccess: refresh }),
    revoke: useMutation({ mutationFn: teamApi.revoke, onSuccess: refresh }),
    disable: useMutation({ mutationFn: teamApi.disable, onSuccess: refresh }),
    enable: useMutation({ mutationFn: teamApi.enable, onSuccess: refresh }),
    remove: useMutation({ mutationFn: teamApi.remove, onSuccess: refresh }),
  }
}

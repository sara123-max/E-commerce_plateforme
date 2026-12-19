import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { apiClient } from '@/lib/api-client'
import type { PagedResult } from '@/types/api'

/** The dashboard bell (API /notifications, D32): MY notifications in the current shop. */
export type NotificationType =
  | 'NewOrder'
  | 'OrderConfirmed'
  | 'OrderShipped'
  | 'OrderDelivered'
  | 'OrderCancelled'

export interface AppNotification {
  id: number
  type: NotificationType
  title: string
  body: string
  /** Dashboard page to open, e.g. "/dashboard/orders/1001". */
  link: string | null
  orderNumber: number | null
  createdAt: string
  isRead: boolean
}

/** How often the bell asks for new notifications while the dashboard is open. */
export const UNREAD_POLL_MS = 30_000

export const notificationsApi = {
  latest: () =>
    apiClient.get<PagedResult<AppNotification>>('/notifications?pageSize=10'),
  unreadCount: () =>
    apiClient.get<{ count: number }>('/notifications/unread-count'),
  markRead: (id: number) => apiClient.post<void>(`/notifications/${id}/read`),
  markAllRead: () =>
    apiClient.post<{ count: number }>('/notifications/read-all'),
}

export const notificationKeys = {
  all: ['notifications'] as const,
  latest: ['notifications', 'latest'] as const,
  unread: ['notifications', 'unread'] as const,
}

export function useUnreadNotificationCount() {
  return useQuery({
    queryKey: notificationKeys.unread,
    queryFn: notificationsApi.unreadCount,
    refetchInterval: UNREAD_POLL_MS,
    refetchIntervalInBackground: false,
  })
}

export function useLatestNotifications(enabled: boolean) {
  return useQuery({
    queryKey: notificationKeys.latest,
    queryFn: notificationsApi.latest,
    enabled,
  })
}

export function useNotificationActions() {
  const queryClient = useQueryClient()
  const refresh = () =>
    queryClient.invalidateQueries({ queryKey: notificationKeys.all })
  return {
    markRead: useMutation({
      mutationFn: notificationsApi.markRead,
      onSuccess: refresh,
    }),
    markAllRead: useMutation({
      mutationFn: notificationsApi.markAllRead,
      onSuccess: refresh,
    }),
  }
}

import { keepPreviousData, useQuery } from '@tanstack/react-query'
import { apiClient } from '@/lib/api-client'
import type { PagedResult } from '@/types/api'
import { toQuery } from '../orders/orders-api'

/** One line of the audit log (API /audit-logs, D49). Old / new values are JSON text, never secrets. */
export interface AuditLogEntry {
  id: number
  timestamp: string
  action: string
  userId: string | null
  userName: string | null
  storeId: number | null
  storeName: string | null
  entityType: string | null
  entityId: string | null
  oldValues: string | null
  newValues: string | null
  ipAddress: string | null
}

export interface AuditLogParams {
  page?: number
  pageSize?: number
  /** Exact action, or a family ending with a dot ("Data."). */
  action?: string
  entityType?: string
  entityId?: string
  /** ISO moments. */
  from?: string
  to?: string
}

export const auditApi = {
  shop: (params: AuditLogParams) =>
    apiClient.get<PagedResult<AuditLogEntry>>(`/audit-logs${toQuery(params)}`),
}

export function useShopAuditLog(params: AuditLogParams) {
  return useQuery({
    queryKey: ['audit-logs', params],
    queryFn: () => auditApi.shop(params),
    placeholderData: keepPreviousData,
  })
}

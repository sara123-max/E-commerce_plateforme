import { QueryClient } from '@tanstack/react-query'
import { ApiError } from '@/lib/api-client'

/**
 * Server-state cache shared by the whole app.
 * - Data is considered fresh for 30 s (avoids refetching on every navigation).
 * - Client errors (4xx) are never retried: retrying a 403 or a validation error cannot succeed.
 * - Network/server errors are retried once.
 */
export function createQueryClient() {
  return new QueryClient({
    defaultOptions: {
      queries: {
        staleTime: 30_000,
        refetchOnWindowFocus: false,
        retry: (failureCount, error) => {
          if (
            error instanceof ApiError &&
            error.status >= 400 &&
            error.status < 500
          ) {
            return false
          }
          return failureCount < 1
        },
      },
      mutations: {
        retry: false,
      },
    },
  })
}

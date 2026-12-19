import { useState, type ReactNode } from 'react'
import { QueryClientProvider } from '@tanstack/react-query'
import { Toaster } from 'sonner'
import { createQueryClient } from '@/app/query-client'
import { SessionBootstrap } from '@/features/auth/session/SessionBootstrap'

/**
 * Global providers shared by every area of the app (platform, dashboard, storefront).
 * The merchant session is only restored on the platform address: a storefront has its own customer
 * session (the merchant's cookie is never sent to a shop's address anyway).
 */
export function AppProviders({
  children,
  area = 'platform',
}: {
  children: ReactNode
  area?: 'platform' | 'storefront'
}) {
  // One QueryClient per app instance (kept stable across re-renders).
  const [queryClient] = useState(createQueryClient)

  return (
    <QueryClientProvider client={queryClient}>
      {area === 'platform' ? <SessionBootstrap /> : null}
      {children}
      <Toaster position="top-center" richColors closeButton />
    </QueryClientProvider>
  )
}

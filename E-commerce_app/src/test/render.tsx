import type { ReactElement } from 'react'
import { render } from '@testing-library/react'
import { QueryClientProvider } from '@tanstack/react-query'
import {
  createMemoryRouter,
  RouterProvider,
  type RouteObject,
} from 'react-router'
import { createQueryClient } from '@/app/query-client'

/** Renders a component with the same providers as the real app (fresh cache per test). */
export function renderWithProviders(ui: ReactElement) {
  const queryClient = createQueryClient()
  return render(
    <QueryClientProvider client={queryClient}>{ui}</QueryClientProvider>
  )
}

/** Renders the given routes at a URL, with the app providers. */
export function renderRoutes(routes: RouteObject[], initialPath = '/') {
  const router = createMemoryRouter(routes, { initialEntries: [initialPath] })
  return renderWithProviders(<RouterProvider router={router} />)
}

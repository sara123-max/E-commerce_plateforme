import { describe, expect, it } from 'vitest'
import { screen } from '@testing-library/react'
import { routes } from '@/app/router'
import { renderRoutes } from '@/test/render'

describe('application routes', () => {
  it('renders the home page inside the platform layout', async () => {
    renderRoutes(routes, '/')

    expect(
      await screen.findByRole('heading', { level: 1, name: 'TUNIshop' })
    ).toBeInTheDocument()
    // Header: the logo and the "TUNIshop" wordmark.
    expect(screen.getByRole('link', { name: 'TUNIshop' })).toHaveAttribute(
      'href',
      '/'
    )
  })

  it('renders the 404 page for an unknown URL', async () => {
    renderRoutes(routes, '/cette-page-nexiste-pas')

    expect(
      await screen.findByRole('heading', { name: 'Page introuvable' })
    ).toBeInTheDocument()
    expect(
      screen.getByRole('link', { name: "Retour à l'accueil" })
    ).toBeInTheDocument()
  })
})

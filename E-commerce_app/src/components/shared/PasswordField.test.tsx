import { describe, expect, it } from 'vitest'
import { render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { PasswordField } from '@/components/shared/PasswordField'

describe('PasswordField', () => {
  it('hides the password and lets the user show it', async () => {
    const user = userEvent.setup()
    render(<PasswordField label="Mot de passe" />)

    const input = screen.getByLabelText('Mot de passe')
    expect(input).toHaveAttribute('type', 'password')

    await user.click(
      screen.getByRole('button', { name: 'Afficher le mot de passe' })
    )
    expect(input).toHaveAttribute('type', 'text')

    await user.click(
      screen.getByRole('button', { name: 'Masquer le mot de passe' })
    )
    expect(input).toHaveAttribute('type', 'password')
  })

  it('links the error message to the input', () => {
    render(<PasswordField label="Mot de passe" error="Trop court." />)

    const input = screen.getByLabelText('Mot de passe')
    expect(input).toHaveAttribute('aria-invalid', 'true')
    expect(input).toHaveAccessibleDescription('Trop court.')
  })
})

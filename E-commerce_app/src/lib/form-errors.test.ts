import { describe, expect, it, vi } from 'vitest'
import { ApiError } from '@/lib/api-client'
import { applyServerErrors } from '@/lib/form-errors'

describe('applyServerErrors', () => {
  it('puts server messages under the matching fields, whatever the key case', () => {
    const setError = vi.fn()
    const error = new ApiError(400, 'x', {
      errors: { NewPassword: ['Trop court.'], email: ['Déjà utilisé.'] },
    })

    const formMessage = applyServerErrors(error, setError, [
      'newPassword',
      'email',
    ])

    expect(formMessage).toBeNull()
    expect(setError).toHaveBeenCalledWith('newPassword', {
      type: 'server',
      message: 'Trop court.',
    })
    expect(setError).toHaveBeenCalledWith('email', {
      type: 'server',
      message: 'Déjà utilisé.',
    })
  })

  it('returns messages of fields that are not in the form', () => {
    const error = new ApiError(400, 'x', {
      errors: { token: ['Lien expiré.'] },
    })

    expect(applyServerErrors(error, vi.fn(), ['newPassword'])).toBe(
      'Lien expiré.'
    )
  })

  it('returns the error message when there are no field errors', () => {
    const error = new ApiError(401, 'Identifiant ou mot de passe incorrect.')

    expect(applyServerErrors(error, vi.fn(), ['password'])).toBe(
      'Identifiant ou mot de passe incorrect.'
    )
  })
})

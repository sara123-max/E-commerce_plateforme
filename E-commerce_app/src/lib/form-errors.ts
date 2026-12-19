import type { FieldValues, Path, UseFormSetError } from 'react-hook-form'
import { ApiError } from '@/lib/api-client'

const UNEXPECTED = 'Une erreur inattendue est survenue. Veuillez réessayer.'

/**
 * Shows server validation messages under the matching form fields (keys compared without case:
 * the API sends "newPassword", "email"…). Returns the message to show for the whole form:
 * the messages of fields that are not in the form, or the error message; null when every
 * message found its field.
 */
export function applyServerErrors<T extends FieldValues>(
  error: unknown,
  setError: UseFormSetError<T>,
  fields: readonly Path<T>[]
): string | null {
  if (!(error instanceof ApiError)) {
    return UNEXPECTED
  }

  const leftovers: string[] = []
  let assigned = 0

  for (const [key, messages] of Object.entries(error.fieldErrors)) {
    const field = fields.find((f) => f.toLowerCase() === key.toLowerCase())
    if (field && messages.length > 0) {
      setError(field, { type: 'server', message: messages[0] })
      assigned++
    } else {
      leftovers.push(...messages)
    }
  }

  if (leftovers.length > 0) {
    return leftovers.join(' ')
  }

  return assigned > 0 ? null : error.message
}

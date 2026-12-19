import { describe, expect, it } from 'vitest'
import { render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { useForm } from 'react-hook-form'
import { zodResolver } from '@hookform/resolvers/zod'
import { z } from 'zod'
import { Button } from '@/components/ui/button'
import { TextField } from '@/components/shared/TextField'

// Minimal form proving the React Hook Form + Zod + TextField wiring used by every future form.
const schema = z.object({
  email: z.email("L'adresse e-mail est invalide."),
})

function ExampleForm({ onValid }: { onValid: (email: string) => void }) {
  const {
    register,
    handleSubmit,
    formState: { errors },
  } = useForm<z.infer<typeof schema>>({ resolver: zodResolver(schema) })

  return (
    <form onSubmit={handleSubmit((values) => onValid(values.email))} noValidate>
      <TextField
        label="Adresse e-mail"
        type="email"
        {...register('email')}
        error={errors.email?.message}
      />
      <Button type="submit">Continuer</Button>
    </form>
  )
}

describe('TextField with React Hook Form + Zod', () => {
  it('shows the French validation message and marks the field invalid', async () => {
    const user = userEvent.setup()
    render(<ExampleForm onValid={() => {}} />)

    await user.type(screen.getByLabelText('Adresse e-mail'), 'pas-un-email')
    await user.click(screen.getByRole('button', { name: 'Continuer' }))

    const input = screen.getByLabelText('Adresse e-mail')
    expect(await screen.findByRole('alert')).toHaveTextContent(
      "L'adresse e-mail est invalide."
    )
    expect(input).toHaveAttribute('aria-invalid', 'true')
    expect(input).toHaveAccessibleDescription("L'adresse e-mail est invalide.")
  })

  it('submits the value when it is valid', async () => {
    const user = userEvent.setup()
    const submitted: string[] = []
    render(<ExampleForm onValid={(email) => submitted.push(email)} />)

    await user.type(
      screen.getByLabelText('Adresse e-mail'),
      'marchand@tunishop.tn'
    )
    await user.click(screen.getByRole('button', { name: 'Continuer' }))

    await screen.findByLabelText('Adresse e-mail')
    expect(submitted).toEqual(['marchand@tunishop.tn'])
    expect(screen.queryByRole('alert')).not.toBeInTheDocument()
  })
})

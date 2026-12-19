import { useState } from 'react'
import { describe, expect, it } from 'vitest'
import { render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { CodeInput } from '@/components/shared/CodeInput'

function Harness() {
  const [value, setValue] = useState('')
  return (
    <>
      <CodeInput
        label="Code de vérification"
        value={value}
        onChange={setValue}
      />
      <output>{value}</output>
    </>
  )
}

const box = (n: number) => screen.getByLabelText(`Chiffre ${n} sur 6`)

describe('CodeInput', () => {
  it('moves to the next box while typing', async () => {
    const user = userEvent.setup()
    render(<Harness />)

    await user.click(box(1))
    await user.keyboard('123')

    expect(screen.getByRole('status')).toHaveTextContent('123')
    expect(box(4)).toHaveFocus()
  })

  it('ignores letters', async () => {
    const user = userEvent.setup()
    render(<Harness />)

    await user.click(box(1))
    await user.keyboard('a1b')

    expect(screen.getByRole('status')).toHaveTextContent(/^1$/)
  })

  it('fills every box when a code is pasted', async () => {
    const user = userEvent.setup()
    render(<Harness />)

    await user.click(box(1))
    await user.paste('482 913')

    expect(screen.getByRole('status')).toHaveTextContent('482913')
    expect(box(6)).toHaveValue('3')
  })

  it('goes back and clears with Backspace', async () => {
    const user = userEvent.setup()
    render(<Harness />)

    await user.click(box(1))
    await user.keyboard('12')
    await user.keyboard('{Backspace}')

    expect(screen.getByRole('status')).toHaveTextContent(/^1$/)
    expect(box(2)).toHaveFocus()
  })
})

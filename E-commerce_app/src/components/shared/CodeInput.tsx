import { useRef, type ClipboardEvent, type KeyboardEvent } from 'react'
import { cn } from '@/lib/utils'

interface CodeInputProps {
  value: string
  onChange: (value: string) => void
  length?: number
  /** Accessible name of the group, e.g. "Code de vérification". */
  label: string
  error?: string
  disabled?: boolean
  autoFocus?: boolean
}

/**
 * One box per digit (Figma step 2). Typing moves to the next box, Backspace goes back,
 * the arrows move between boxes, and pasting (or the phone's one-time-code autofill)
 * fills every box at once.
 */
export function CodeInput({
  value,
  onChange,
  length = 6,
  label,
  error,
  disabled,
  autoFocus,
}: CodeInputProps) {
  const inputs = useRef<(HTMLInputElement | null)[]>([])
  const digits = Array.from({ length }, (_, i) => value[i] ?? '')
  const errorId = `${label.replace(/\s+/g, '-').toLowerCase()}-error`

  function focus(index: number) {
    const target = inputs.current[Math.max(0, Math.min(length - 1, index))]
    target?.focus()
    target?.select()
  }

  /** Writes digits starting at `index` (one typed digit, or several pasted/autofilled). */
  function fill(index: number, typed: string) {
    const clean = typed.replace(/\D/g, '')
    if (!clean) {
      return
    }
    const next = [...digits]
    clean
      .slice(0, length - index)
      .split('')
      .forEach((digit, offset) => {
        next[index + offset] = digit
      })
    onChange(next.join('').slice(0, length))
    focus(Math.min(index + clean.length, length - 1))
  }

  function onKeyDown(index: number, event: KeyboardEvent<HTMLInputElement>) {
    if (event.key === 'Backspace') {
      event.preventDefault()
      const next = [...digits]
      if (next[index]) {
        next[index] = ''
      } else if (index > 0) {
        next[index - 1] = ''
        focus(index - 1)
      }
      onChange(next.join(''))
    } else if (event.key === 'ArrowLeft') {
      event.preventDefault()
      focus(index - 1)
    } else if (event.key === 'ArrowRight') {
      event.preventDefault()
      focus(index + 1)
    }
  }

  function onPaste(index: number, event: ClipboardEvent<HTMLInputElement>) {
    event.preventDefault()
    fill(index, event.clipboardData.getData('text'))
  }

  return (
    <div className="space-y-2">
      <div
        role="group"
        aria-label={label}
        aria-describedby={error ? errorId : undefined}
        className="flex gap-2 sm:gap-3"
      >
        {digits.map((digit, index) => (
          <input
            key={index}
            ref={(element) => {
              inputs.current[index] = element
            }}
            value={digit}
            onChange={(event) => fill(index, event.target.value)}
            onKeyDown={(event) => onKeyDown(index, event)}
            onPaste={(event) => onPaste(index, event)}
            onFocus={(event) => event.target.select()}
            inputMode="numeric"
            autoComplete={index === 0 ? 'one-time-code' : 'off'}
            aria-label={`Chiffre ${index + 1} sur ${length}`}
            aria-invalid={error ? true : undefined}
            disabled={disabled}
            autoFocus={autoFocus && index === 0}
            className={cn(
              'border-input focus-visible:border-ring focus-visible:ring-ring/50 aria-invalid:border-destructive h-14 w-full min-w-0 rounded-lg border bg-transparent text-center text-xl font-medium transition-colors outline-none focus-visible:ring-3 disabled:opacity-50 sm:h-16'
            )}
          />
        ))}
      </div>
      {error ? (
        <p id={errorId} role="alert" className="text-destructive text-sm">
          {error}
        </p>
      ) : null}
    </div>
  )
}

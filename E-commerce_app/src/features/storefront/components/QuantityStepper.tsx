import { Minus, Plus } from 'lucide-react'
import { cn } from '@/lib/utils'

/** Figma "− 1 +" pill. */
export function QuantityStepper({
  value,
  onChange,
  min = 1,
  max,
  disabled,
  label = 'Quantité',
  className,
}: {
  value: number
  onChange: (value: number) => void
  min?: number
  max: number
  disabled?: boolean
  label?: string
  className?: string
}) {
  return (
    <div
      role="group"
      aria-label={label}
      className={cn(
        'inline-flex h-11 items-center justify-between gap-4 rounded-full bg-[#F0F0F0] px-4',
        className
      )}
    >
      <button
        type="button"
        onClick={() => onChange(value - 1)}
        disabled={disabled || value <= min}
        aria-label="Diminuer la quantité"
        className="disabled:opacity-30"
      >
        <Minus className="size-4" aria-hidden />
      </button>
      <span className="min-w-6 text-center font-medium" aria-live="polite">
        {value}
      </span>
      <button
        type="button"
        onClick={() => onChange(value + 1)}
        disabled={disabled || value >= max}
        aria-label="Augmenter la quantité"
        className="disabled:opacity-30"
      >
        <Plus className="size-4" aria-hidden />
      </button>
    </div>
  )
}

import type { ReactNode } from 'react'
import { cn } from '@/lib/utils'

const tones = {
  // Figma: "Active" green, "Inactive" red, small bordered labels.
  success: 'border-[#00B69B]/40 bg-[#CCF0EB] text-[#00866F]',
  danger: 'border-[#EF3826]/40 bg-[#FCD7D4] text-[#C4261A]',
  warning: 'border-amber-400/50 bg-amber-100 text-amber-800',
  info: 'border-sky-400/50 bg-sky-100 text-sky-800',
  neutral: 'border-border bg-muted text-muted-foreground',
} as const

export type StatusTone = keyof typeof tones

/** Coloured status label (Actif, Inactif, Stock faible…). The text always says the status: colour is a help only. */
export function StatusPill({
  tone,
  children,
  className,
}: {
  tone: StatusTone
  children: ReactNode
  className?: string
}) {
  return (
    <span
      className={cn(
        'inline-flex h-6 items-center rounded-md border px-2.5 text-xs font-semibold whitespace-nowrap',
        tones[tone],
        className
      )}
    >
      {children}
    </span>
  )
}

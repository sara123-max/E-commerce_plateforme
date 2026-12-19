import type { ReactNode } from 'react'
import { AlertCircle, Info } from 'lucide-react'
import { cn } from '@/lib/utils'

/** Message for the whole form (server error, expired session…). Announced by screen readers. */
export function FormAlert({
  children,
  variant = 'error',
}: {
  children: ReactNode
  variant?: 'error' | 'info'
}) {
  const Icon = variant === 'error' ? AlertCircle : Info
  return (
    <div
      role={variant === 'error' ? 'alert' : 'status'}
      className={cn(
        'flex items-start gap-2 rounded-lg border px-3 py-2.5 text-sm',
        variant === 'error'
          ? 'border-destructive/30 bg-destructive/10 text-destructive'
          : 'border-primary/30 bg-primary/10 text-foreground'
      )}
    >
      <Icon className="mt-0.5 size-4 shrink-0" aria-hidden />
      <div>{children}</div>
    </div>
  )
}

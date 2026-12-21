import type { ReactNode } from 'react'
import { Loader2 } from 'lucide-react'
import { cn } from '@/lib/utils'

export function AdminCard({
  children,
  className,
}: {
  children: ReactNode
  className?: string
}) {
  return (
    <div className={cn('rounded-2xl bg-white p-4 shadow-sm md:p-6', className)}>
      {children}
    </div>
  )
}

export function AdminLoading({ children }: { children: ReactNode }) {
  return (
    <p
      role="status"
      className="text-muted-foreground flex items-center justify-center gap-2 py-16 text-sm"
    >
      <Loader2 className="size-4 animate-spin" aria-hidden />
      {children}
    </p>
  )
}

export function AdminEmpty({ children }: { children: ReactNode }) {
  return (
    <p className="text-muted-foreground py-16 text-center text-sm">
      {children}
    </p>
  )
}

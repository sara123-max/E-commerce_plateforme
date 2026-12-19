import { CircleCheck, House } from 'lucide-react'
import { cn } from '@/lib/utils'

/** "Delivered" icon: a house with a small check, as in the status chart. */
export function DeliveredIcon({ className }: { className?: string }) {
  return (
    <span className={cn('relative inline-flex', className)}>
      <House className="size-full" aria-hidden />
      <CircleCheck
        className="absolute -right-0.5 -bottom-0.5 size-[55%] rounded-full fill-current stroke-white"
        aria-hidden
      />
    </span>
  )
}

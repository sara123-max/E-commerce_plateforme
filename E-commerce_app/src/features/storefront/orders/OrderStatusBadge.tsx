import { cn } from '@/lib/utils'
import { ORDER_STATUS_LABELS, type OrderStatus } from './orders-api'

const tones: Record<OrderStatus, string> = {
  Pending: 'bg-amber-100 text-amber-900',
  Confirmed: 'bg-sky-100 text-sky-900',
  Preparing: 'bg-sky-100 text-sky-900',
  Shipped: 'bg-indigo-100 text-indigo-900',
  Delivered: 'bg-green-100 text-green-900',
  Cancelled: 'bg-[#FF3333]/10 text-[#B42318]',
  Returned: 'bg-black/5 text-black/70',
}

/** The order's status as a coloured label (the text always says it: colour only helps). */
export function OrderStatusBadge({
  status,
  className,
}: {
  status: OrderStatus
  className?: string
}) {
  return (
    <span
      className={cn(
        'inline-flex items-center rounded-full px-3 py-1 text-xs font-semibold whitespace-nowrap',
        tones[status],
        className
      )}
    >
      {ORDER_STATUS_LABELS[status]}
    </span>
  )
}

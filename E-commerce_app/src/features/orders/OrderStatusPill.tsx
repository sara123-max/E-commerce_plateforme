import { cn } from '@/lib/utils'
import { orderStatusColors, orderStatusLabels } from './order-labels'
import { orderStatusIcons } from './order-icons'
import type { OrderStatus } from './orders-api'

const sizes = {
  // Same box as the payment labels (StatusPill): 24 px high, soft corners, 1 px border.
  sm: { box: 'h-6 gap-1 rounded-md border px-2.5 text-xs', icon: 'size-3.5' },
  md: {
    box: 'h-8 gap-1.5 rounded-lg border px-2.5 text-[13px]',
    icon: 'size-4',
  },
} as const

/** An order's status as a soft-cornered box with its icon, in the order status colours. */
export function OrderStatusPill({
  status,
  size = 'sm',
  muted = false,
  current = false,
  className,
}: {
  status: OrderStatus
  size?: keyof typeof sizes
  /** A step not reached yet (progress view): drawn in grey. */
  muted?: boolean
  /** The order's current step (progress view): stronger border. */
  current?: boolean
  className?: string
}) {
  const colors = muted
    ? { background: '#F8FAFC', border: '#CBD5E1', text: '#94A3B8' }
    : orderStatusColors[status]
  const Icon = orderStatusIcons[status]

  return (
    <span
      style={{
        backgroundColor: colors.background,
        borderColor: current ? colors.text : colors.border,
        color: colors.text,
        boxShadow: current ? `0 0 0 1px ${colors.text}` : undefined,
      }}
      className={cn(
        'inline-flex shrink-0 items-center font-semibold whitespace-nowrap',
        sizes[size].box,
        className
      )}
    >
      <Icon className={cn('shrink-0', sizes[size].icon)} aria-hidden />
      {orderStatusLabels[status]}
    </span>
  )
}

import {
  BadgeCheck,
  CircleX,
  Clock,
  Package,
  RotateCcw,
  Truck,
  type LucideIcon,
} from 'lucide-react'
import { DeliveredIcon } from './DeliveredIcon'
import type { OrderStatus } from './orders-api'

/** Icon of each status (also on the buttons that move an order to it). */
export const orderStatusIcons: Record<
  OrderStatus,
  LucideIcon | typeof DeliveredIcon
> = {
  Pending: Clock,
  Confirmed: BadgeCheck,
  Preparing: Package,
  Shipped: Truck,
  Delivered: DeliveredIcon,
  Cancelled: CircleX,
  Returned: RotateCcw,
}

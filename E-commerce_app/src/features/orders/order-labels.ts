import type { StatusTone } from '@/components/shared/StatusPill'
import type { OrderStatus, PaymentStatus } from './orders-api'

export const orderStatusLabels: Record<OrderStatus, string> = {
  Pending: 'En attente',
  Confirmed: 'Confirmée',
  Preparing: 'En préparation',
  Shipped: 'Expédiée',
  Delivered: 'Livrée',
  Cancelled: 'Annulée',
  Returned: 'Retournée',
}

/**
 * Colours of each order status box (the chosen chart, = Tailwind 50 / 700 / 100): light background, text and
 * icon in the 700 shade, subtle 1 px border. The 700 shade is also the colour of the step dots and buttons.
 * The label always says the status: colour only helps.
 */
export const orderStatusColors: Record<
  OrderStatus,
  { background: string; border: string; text: string }
> = {
  Pending: { background: '#F1F5F9', border: '#E2E8F0', text: '#475569' },
  Confirmed: { background: '#EFF6FF', border: '#DBEAFE', text: '#1D4ED8' },
  Preparing: { background: '#FFFBEB', border: '#FEF3C7', text: '#B45309' },
  Shipped: { background: '#EEF2FF', border: '#E0E7FF', text: '#4338CA' },
  Delivered: { background: '#ECFDF5', border: '#D1FAE5', text: '#047857' },
  Cancelled: { background: '#FEF2F2', border: '#FEE2E2', text: '#B91C1C' },
  Returned: { background: '#FFF7ED', border: '#FFEDD5', text: '#C2410C' },
}

/** The normal path of an order (D29), in order. Cancelled and Returned leave it. */
export const orderSteps: OrderStatus[] = [
  'Pending',
  'Confirmed',
  'Preparing',
  'Shipped',
  'Delivered',
]

export const paymentStatusLabels: Record<PaymentStatus, string> = {
  Pending: 'À encaisser',
  Paid: 'Payée',
  Refunded: 'Remboursée',
  Failed: 'Non payée',
}

export const paymentStatusTones: Record<PaymentStatus, StatusTone> = {
  Pending: 'warning',
  Paid: 'success',
  Refunded: 'neutral',
  Failed: 'danger',
}

/** The button that moves an order to this status (D29). */
export const statusActionLabels: Record<OrderStatus, string> = {
  Pending: 'Remettre en attente',
  Confirmed: 'Passer à la confirmation',
  Preparing: 'Passer en préparation',
  Shipped: "Passer à l'expédition",
  Delivered: 'Passer à la livraison',
  Cancelled: 'Annuler la commande',
  Returned: 'Enregistrer un retour',
}

/** Tabs of the order list, in the order of the life cycle. */
export const orderStatusTabs: OrderStatus[] = [
  'Pending',
  'Confirmed',
  'Preparing',
  'Shipped',
  'Delivered',
  'Cancelled',
  'Returned',
]

const dateFormatter = new Intl.DateTimeFormat('fr-FR', {
  day: '2-digit',
  month: '2-digit',
  year: 'numeric',
})
const dateTimeFormatter = new Intl.DateTimeFormat('fr-FR', {
  day: 'numeric',
  month: 'short',
  year: 'numeric',
  hour: '2-digit',
  minute: '2-digit',
})

/** "18/12/2026". */
export const formatDate = (iso: string) => dateFormatter.format(new Date(iso))

/** "18 déc. 2026, 10:00". */
export const formatDateTime = (iso: string) =>
  dateTimeFormatter.format(new Date(iso))

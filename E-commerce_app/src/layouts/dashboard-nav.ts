import {
  CreditCard,
  FolderTree,
  History,
  LayoutGrid,
  LayoutTemplate,
  Package,
  ShoppingCart,
  TicketPercent,
  UserCog,
  Truck,
  Users,
  Warehouse,
  type LucideIcon,
} from 'lucide-react'
import { Permissions, type Permission } from '@/lib/permissions'

export interface DashboardNavItem {
  to: string
  label: string
  icon: LucideIcon
  /** Hidden when the member's role does not have it (the API refuses anyway). */
  permission?: Permission
  /** Active only on this exact address (the dashboard home). */
  end?: boolean
  /** Shows the number of stock alerts next to the entry. */
  stockAlertsBadge?: boolean
}

/** Sidebar of the merchant back-office. Modules are added here as they are built. */
export const dashboardNav: DashboardNavItem[] = [
  { to: '/dashboard', label: 'Tableau de bord', icon: LayoutGrid, end: true },
  {
    to: '/dashboard/orders',
    label: 'Commandes',
    icon: ShoppingCart,
    permission: Permissions.OrdersRead,
  },
  {
    to: '/dashboard/customers',
    label: 'Clients',
    icon: Users,
    permission: Permissions.CustomersRead,
  },
  {
    to: '/dashboard/coupons',
    label: 'Coupons',
    icon: TicketPercent,
    permission: Permissions.CouponsManage,
  },
  {
    to: '/dashboard/products',
    label: 'Produits',
    icon: Package,
    permission: Permissions.ProductsRead,
  },
  {
    to: '/dashboard/categories',
    label: 'Catégories',
    icon: FolderTree,
    permission: Permissions.ProductsRead,
  },
  {
    to: '/dashboard/stock',
    label: 'Stock',
    icon: Warehouse,
    permission: Permissions.ProductsRead,
    stockAlertsBadge: true,
  },
  {
    to: '/dashboard/delivery',
    label: 'Livraison',
    icon: Truck,
    permission: Permissions.DeliveryManage,
  },
  {
    to: '/dashboard/homepage',
    label: "Page d'accueil",
    icon: LayoutTemplate,
    permission: Permissions.ThemesManage,
  },
  {
    to: '/dashboard/team',
    label: 'Équipe',
    icon: UserCog,
    permission: Permissions.MembersManage,
  },
  {
    to: '/dashboard/subscription',
    label: 'Abonnement',
    icon: CreditCard,
    permission: Permissions.SubscriptionRead,
  },
  {
    to: '/dashboard/audit',
    label: "Journal d'audit",
    icon: History,
    permission: Permissions.AuditRead,
  },
]

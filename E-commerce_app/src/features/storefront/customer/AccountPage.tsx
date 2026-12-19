import { NavLink, Outlet, useNavigate } from 'react-router'
import { useQueryClient } from '@tanstack/react-query'
import {
  LogOut,
  MapPin,
  Package,
  UserRound,
  type LucideIcon,
} from 'lucide-react'
import { cn } from '@/lib/utils'
import { storefrontKeys } from '../api/catalogue-api'
import { shopContainer } from '../layout/shop-context'
import { endCustomerSession, useCustomerSession } from './customer-session'

const sections: { to: string; label: string; icon: LucideIcon }[] = [
  { to: '/account/orders', label: 'Mes commandes', icon: Package },
  { to: '/account/addresses', label: 'Mes adresses', icon: MapPin },
  { to: '/account/profile', label: 'Mon profil', icon: UserRound },
]

/**
 * Espace Client (US-074..077): the customer's orders, addresses and profile in this shop.
 * The sections are child routes shown next to the menu (above it on phones).
 */
export function AccountPage() {
  const session = useCustomerSession()
  const navigate = useNavigate()
  const queryClient = useQueryClient()

  if (session.status !== 'authenticated') return null
  const { customer } = session.session

  const signOut = async () => {
    await endCustomerSession()
    // Nothing of the customer stays in memory (cart, orders, addresses…).
    queryClient.removeQueries({ queryKey: [...storefrontKeys.all(), 'cart'] })
    queryClient.removeQueries({
      queryKey: [...storefrontKeys.all(), 'account'],
    })
    navigate('/', { replace: true })
  }

  return (
    <div className={cn(shopContainer, 'py-8 md:py-10')}>
      <div className="mb-6 border-b border-black/10 pb-6 md:mb-8">
        <h1 className="text-3xl font-black uppercase md:text-4xl">
          Mon compte
        </h1>
        <p className="mt-2 text-black/60">
          Bonjour {customer.fullName} · {customer.email ?? customer.phone}
        </p>
      </div>

      <div className="grid grid-cols-[minmax(0,1fr)] items-start gap-6 lg:grid-cols-[240px_minmax(0,1fr)] lg:gap-10">
        <nav aria-label="Mon compte" className="min-w-0 lg:sticky lg:top-28">
          <ul className="-mx-4 flex gap-2 overflow-x-auto px-4 pb-1 lg:mx-0 lg:flex-col lg:gap-1 lg:px-0">
            {sections.map(({ to, label, icon: Icon }) => (
              <li key={to} className="shrink-0">
                <NavLink
                  to={to}
                  className={({ isActive }) =>
                    cn(
                      'flex items-center gap-3 rounded-full px-4 py-2.5 text-sm font-medium whitespace-nowrap transition-colors lg:rounded-xl',
                      isActive
                        ? 'bg-black text-white'
                        : 'bg-[#F0F0F0] text-black/70 hover:text-black lg:bg-transparent lg:hover:bg-[#F0F0F0]'
                    )
                  }
                >
                  <Icon className="size-4" aria-hidden />
                  {label}
                </NavLink>
              </li>
            ))}
            <li className="shrink-0 lg:mt-4 lg:border-t lg:border-black/10 lg:pt-4">
              <button
                type="button"
                onClick={signOut}
                className="flex items-center gap-3 rounded-full px-4 py-2.5 text-sm font-medium whitespace-nowrap text-black/60 hover:text-black lg:w-full lg:rounded-xl lg:hover:bg-[#F0F0F0]"
              >
                <LogOut className="size-4" aria-hidden />
                Se déconnecter
              </button>
            </li>
          </ul>
        </nav>

        <div className="min-w-0">
          <Outlet />
        </div>
      </div>
    </div>
  )
}

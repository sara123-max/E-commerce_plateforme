import { useState } from 'react'
import { Link, NavLink, Outlet } from 'react-router'
import { Dialog as DialogPrimitive } from 'radix-ui'
import {
  Activity,
  CreditCard,
  FileWarning,
  History,
  Layers,
  Loader2,
  Menu,
  Power,
  ReceiptText,
  Store,
  X,
  type LucideIcon,
} from 'lucide-react'
import { useSession } from '@/features/auth/session/use-session'
import { useSignOut } from '@/features/auth/session/use-sign-out'
import { cn } from '@/lib/utils'
import { TuniShopLogo } from '@/components/shared/TuniShopLogo'

interface AdminNavItem {
  to: string
  label: string
  icon: LucideIcon
  end?: boolean
}

/** Sidebar of the Super Admin area. The API checks the SuperAdmin role on every call (D50). */
const adminNav: AdminNavItem[] = [
  { to: '/admin', label: 'Boutiques', icon: Store, end: true },
  { to: '/admin/payments', label: 'Paiements en attente', icon: CreditCard },
  { to: '/admin/subscriptions', label: 'Abonnements', icon: ReceiptText },
  { to: '/admin/plans', label: 'Formules', icon: Layers },
  { to: '/admin/audit', label: "Journal d'audit", icon: History },
  { to: '/admin/monitoring', label: 'Supervision', icon: Activity },
  { to: '/admin/logs', label: 'Journaux système', icon: FileWarning },
]

/** Super Admin layout: same look as the merchant back-office (white sidebar, grey page, white cards). */
export function AdminLayout() {
  const session = useSession()
  const [mobileOpen, setMobileOpen] = useState(false)
  if (session.status !== 'authenticated') return null
  const { user } = session.session

  return (
    <div className="flex min-h-screen bg-[#F5F6FA]">
      <aside className="sticky top-0 hidden h-screen w-64 shrink-0 flex-col border-r bg-white md:flex">
        <div className="flex h-16 items-center px-5">
          <Link
            to="/admin"
            className="text-primary text-xl font-bold tracking-tight"
          >
            <TuniShopLogo />
          </Link>
          <span className="ml-2 rounded-md bg-[#D9E1F1] px-2 py-0.5 text-[11px] font-semibold text-[#1E2E4F]">
            ADMIN
          </span>
        </div>
        <SidebarContent />
      </aside>

      <div className="flex min-w-0 flex-1 flex-col">
        <header className="sticky top-0 z-30 flex h-16 items-center gap-3 border-b bg-white px-4 md:px-8">
          <MobileNav open={mobileOpen} onOpenChange={setMobileOpen} />
          <p className="font-semibold">Administration de la plateforme</p>
          <div className="ml-auto text-right text-sm leading-tight">
            <p className="font-semibold">{user.fullName}</p>
            <p className="text-muted-foreground text-xs">
              Super administrateur
            </p>
          </div>
        </header>
        <main className="flex-1 px-4 py-6 md:px-8 md:py-8">
          <div className="mx-auto w-full max-w-7xl">
            <Outlet />
          </div>
        </main>
      </div>
    </div>
  )
}

function SidebarContent({ onNavigate }: { onNavigate?: () => void }) {
  const { signOut, pending } = useSignOut()
  return (
    <>
      <nav
        aria-label="Menu administration"
        className="flex-1 overflow-y-auto py-2"
      >
        <ul className="space-y-1">
          {adminNav.map((item) => (
            <li key={item.to} className="px-3">
              <NavLink
                to={item.to}
                end={item.end}
                onClick={onNavigate}
                className={({ isActive }) =>
                  cn(
                    'focus-visible:ring-ring/50 flex h-11 items-center gap-3 rounded-lg px-3 text-sm font-medium outline-none focus-visible:ring-3',
                    isActive
                      ? 'bg-primary text-white'
                      : 'text-foreground/70 hover:bg-muted hover:text-foreground'
                  )
                }
              >
                <item.icon className="size-5 shrink-0" aria-hidden />
                {item.label}
              </NavLink>
            </li>
          ))}
        </ul>
      </nav>
      <div className="border-t p-3">
        <button
          type="button"
          onClick={signOut}
          disabled={pending}
          className="text-foreground/70 hover:bg-destructive/10 hover:text-destructive focus-visible:ring-ring/50 flex h-11 w-full items-center gap-3 rounded-lg px-3 text-sm font-medium outline-none focus-visible:ring-3 disabled:opacity-50"
        >
          {pending ? (
            <Loader2 className="size-5 shrink-0 animate-spin" aria-hidden />
          ) : (
            <Power className="size-5 shrink-0" aria-hidden />
          )}
          Se déconnecter
        </button>
      </div>
    </>
  )
}

function MobileNav({
  open,
  onOpenChange,
}: {
  open: boolean
  onOpenChange: (open: boolean) => void
}) {
  return (
    <DialogPrimitive.Root open={open} onOpenChange={onOpenChange}>
      <DialogPrimitive.Trigger
        className="text-muted-foreground hover:bg-muted hover:text-foreground focus-visible:ring-ring/50 -ml-2 rounded-lg p-2 outline-none focus-visible:ring-3 md:hidden"
        aria-label="Ouvrir le menu"
      >
        <Menu className="size-5" aria-hidden />
      </DialogPrimitive.Trigger>
      <DialogPrimitive.Portal>
        <DialogPrimitive.Overlay className="fixed inset-0 z-50 bg-black/40 md:hidden" />
        <DialogPrimitive.Content
          className="fixed inset-y-0 left-0 z-50 flex w-72 max-w-[85vw] flex-col bg-white shadow-xl md:hidden"
          aria-describedby={undefined}
        >
          <div className="flex h-16 items-center justify-between px-4">
            <DialogPrimitive.Title className="text-primary text-xl font-bold tracking-tight">
              <TuniShopLogo />
            </DialogPrimitive.Title>
            <DialogPrimitive.Close
              aria-label="Fermer le menu"
              className="text-muted-foreground hover:bg-muted rounded-lg p-2"
            >
              <X className="size-5" aria-hidden />
            </DialogPrimitive.Close>
          </div>
          <SidebarContent onNavigate={() => onOpenChange(false)} />
        </DialogPrimitive.Content>
      </DialogPrimitive.Portal>
    </DialogPrimitive.Root>
  )
}

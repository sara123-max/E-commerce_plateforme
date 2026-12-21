import { useEffect, useState } from 'react'
import { Link, NavLink, Outlet, useNavigate } from 'react-router'
import { Dialog as DialogPrimitive } from 'radix-ui'
import {
  Loader2,
  Menu,
  PanelLeftClose,
  PanelLeftOpen,
  Power,
  ShieldAlert,
  Store,
  X,
} from 'lucide-react'
import { useSession } from '@/features/auth/session/use-session'
import { useSignOut } from '@/features/auth/session/use-sign-out'
import { cn } from '@/lib/utils'
import { useStockSummary } from '@/features/catalogue/stock/stock-api'
import { NotificationBell } from '@/features/notifications/NotificationBell'
import { ShopAccessBanner } from '@/features/subscription/ShopAccessBanner'
import { dashboardNav } from './dashboard-nav'
import { refreshSession } from '@/features/auth/session/session'
import { storefrontUrl } from '@/lib/shop-host'
import { ShopSwitcher } from './ShopSwitcher'
import { ThemePicker } from './ThemePicker'
import { useDashboardTheme } from './dashboard-theme'
import { TuniShopLogo } from '@/components/shared/TuniShopLogo'

/**
 * Merchant back-office layout (Figma "Admin" screens): white sidebar with icons on the left,
 * white top bar, light grey page background, content in white rounded cards.
 * Desktop: the sidebar can be reduced to its icons. Phone: it opens as a side panel.
 * Colours follow the theme chosen in the top bar (blue by default, or grey: D54).
 */
export function DashboardLayout() {
  const session = useSession()
  const [collapsed, setCollapsed] = useState(false)
  const [mobileOpen, setMobileOpen] = useState(false)
  const [theme, setTheme] = useDashboardTheme()

  // Also on <html>: menus and dialogs open in portals outside this layout, and must get the theme's colours.
  useEffect(() => {
    const root = document.documentElement
    root.dataset.dashTheme = theme
    return () => {
      delete root.dataset.dashTheme
    }
  }, [theme])

  if (session.status !== 'authenticated' || !session.session.store) {
    return null // RequireAuth guarantees it; kept for type safety.
  }
  const { user, store } = session.session
  const permissions = store.permissions
  const items = dashboardNav.filter(
    (item) => !item.permission || permissions.includes(item.permission)
  )

  return (
    <div data-dash-theme={theme} className="flex min-h-screen bg-[#F5F6FA]">
      <aside
        className={cn(
          'sticky top-0 hidden h-screen shrink-0 flex-col border-r bg-white transition-[width] duration-200 md:flex',
          collapsed ? 'w-[76px]' : 'w-60'
        )}
      >
        <div
          className={cn(
            'flex h-16 items-center gap-2 px-4',
            collapsed && 'justify-center px-0'
          )}
        >
          {collapsed ? null : (
            <Link
              to="/dashboard"
              className="text-primary flex min-w-0 flex-1 items-center gap-2 truncate text-xl font-bold tracking-tight"
            >
              <TuniShopLogo />
            </Link>
          )}
          <button
            type="button"
            onClick={() => setCollapsed((value) => !value)}
            aria-label={collapsed ? 'Agrandir le menu' : 'Réduire le menu'}
            className="text-muted-foreground hover:text-foreground hover:bg-muted focus-visible:ring-ring/50 rounded-lg p-2 outline-none focus-visible:ring-3"
          >
            {collapsed ? (
              <PanelLeftOpen className="size-5" aria-hidden />
            ) : (
              <PanelLeftClose className="size-5" aria-hidden />
            )}
          </button>
        </div>
        <SidebarContent items={items} collapsed={collapsed} />
      </aside>

      <div className="flex min-w-0 flex-1 flex-col">
        {store.isPlatformAccess ? (
          <div
            role="status"
            className="flex items-center justify-center gap-2 bg-amber-100 px-4 py-2 text-sm text-amber-900"
          >
            <ShieldAlert className="size-4 shrink-0" aria-hidden />
            Accès support : vous agissez dans cette boutique en tant
            qu'administrateur de la plateforme. Chaque action est enregistrée.
            <LeaveSupportAccess />
          </div>
        ) : null}
        <ShopAccessBanner />

        <header className="sticky top-0 z-30 flex h-16 items-center gap-3 border-b bg-white px-4 md:px-8">
          <MobileNav
            items={items}
            open={mobileOpen}
            onOpenChange={setMobileOpen}
          />
          <div className="min-w-0 md:hidden">
            <p className="truncate leading-tight font-semibold">{store.name}</p>
            <p className="text-muted-foreground truncate text-xs">
              {store.subdomain}.tunishop.com
            </p>
          </div>
          <div className="ml-auto flex items-center gap-2 sm:gap-3">
            <NotificationBell />
            <a
              href={storefrontUrl(store.subdomain)}
              target="_blank"
              rel="noopener noreferrer"
              aria-label="Voir ma boutique en ligne (nouvel onglet)"
              title="Voir ma boutique en ligne"
              className="text-muted-foreground hover:bg-muted hover:text-foreground focus-visible:ring-ring/50 rounded-lg p-2 outline-none focus-visible:ring-3"
            >
              <Store className="size-5" aria-hidden />
            </a>
            <ThemePicker theme={theme} onChange={setTheme} />
            <ShopSwitcher user={user} store={store} />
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

function SidebarContent({
  items,
  collapsed,
  onNavigate,
}: {
  items: typeof dashboardNav
  collapsed: boolean
  onNavigate?: () => void
}) {
  const { signOut, pending } = useSignOut()
  const summary = useStockSummary(items.some((item) => item.stockAlertsBadge))
  const alertCount = summary.data
    ? summary.data.lowCount + summary.data.outOfStockCount
    : 0

  return (
    <>
      <nav aria-label="Menu principal" className="flex-1 overflow-y-auto py-2">
        <ul className="space-y-1">
          {items.map((item) => (
            <li key={item.to} className="relative px-3">
              <NavLink
                to={item.to}
                end={item.end}
                onClick={onNavigate}
                title={collapsed ? item.label : undefined}
                className={({ isActive }) =>
                  cn(
                    'focus-visible:ring-ring/50 flex h-11 items-center gap-3 rounded-lg px-3 text-sm font-medium outline-none focus-visible:ring-3',
                    'before:bg-primary before:absolute before:top-1 before:bottom-1 before:left-0 before:w-1 before:rounded-r-md before:opacity-0',
                    collapsed && 'justify-center px-0',
                    isActive
                      ? 'bg-primary text-white before:opacity-100'
                      : 'text-foreground/70 hover:bg-muted hover:text-foreground'
                  )
                }
              >
                <item.icon className="size-5 shrink-0" aria-hidden />
                <span className={cn(collapsed && 'sr-only')}>{item.label}</span>
                {item.stockAlertsBadge && alertCount > 0 ? (
                  <span
                    className={cn(
                      'rounded-full text-xs font-semibold tabular-nums',
                      collapsed
                        ? 'absolute top-1 right-4 size-2.5 overflow-hidden bg-[#EF3826] text-[0px]'
                        : 'flex h-5 min-w-5 items-center justify-center bg-[#EF3826] px-1.5 text-[11px] leading-none font-bold text-white'
                    )}
                  >
                    <span className="sr-only">, </span>
                    {alertCount}
                    <span className="sr-only"> alertes</span>
                  </span>
                ) : null}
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
          title={collapsed ? 'Se déconnecter' : undefined}
          className={cn(
            'text-foreground/70 hover:bg-destructive/10 hover:text-destructive focus-visible:ring-ring/50 flex h-11 w-full items-center gap-3 rounded-lg px-3 text-sm font-medium outline-none focus-visible:ring-3 disabled:opacity-50',
            collapsed && 'justify-center px-0'
          )}
        >
          {pending ? (
            <Loader2 className="size-5 shrink-0 animate-spin" aria-hidden />
          ) : (
            <Power className="size-5 shrink-0" aria-hidden />
          )}
          <span className={cn(collapsed && 'sr-only')}>Se déconnecter</span>
        </button>
      </div>
    </>
  )
}

/** Phone and small tablet: the menu button opens the sidebar as a side panel. */
function MobileNav({
  items,
  open,
  onOpenChange,
}: {
  items: typeof dashboardNav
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
        <DialogPrimitive.Overlay className="data-[state=open]:animate-in data-[state=closed]:animate-out data-[state=closed]:fade-out-0 data-[state=open]:fade-in-0 fixed inset-0 z-50 bg-black/40 md:hidden" />
        <DialogPrimitive.Content
          className="data-[state=open]:animate-in data-[state=closed]:animate-out data-[state=closed]:slide-out-to-left data-[state=open]:slide-in-from-left fixed inset-y-0 left-0 z-50 flex w-72 max-w-[85vw] flex-col bg-white shadow-xl duration-200 md:hidden"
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
          <SidebarContent
            items={items}
            collapsed={false}
            onNavigate={() => onOpenChange(false)}
          />
        </DialogPrimitive.Content>
      </DialogPrimitive.Portal>
    </DialogPrimitive.Root>
  )
}

/**
 * Ends the support access (D19): the platform session is restored from the Super Admin's own refresh cookie
 * (without a shop), then back to the admin area.
 */
function LeaveSupportAccess() {
  const navigate = useNavigate()
  const [pending, setPending] = useState(false)
  async function leave() {
    setPending(true)
    try {
      await refreshSession()
    } finally {
      setPending(false)
      navigate('/admin')
    }
  }
  return (
    <button
      type="button"
      onClick={leave}
      disabled={pending}
      className="ml-2 rounded-md border border-amber-900/30 px-2 py-0.5 font-semibold hover:bg-amber-200 disabled:opacity-50"
    >
      Quitter l'accès support
    </button>
  )
}

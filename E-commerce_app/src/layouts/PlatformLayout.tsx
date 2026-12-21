import { Link, Outlet } from 'react-router'
import { TuniShopLogo } from '@/components/shared/TuniShopLogo'

/** Layout of the public platform website (landing, pricing, contact). */
export function PlatformLayout() {
  return (
    <div className="flex min-h-screen flex-col">
      <header className="border-b">
        <div className="mx-auto flex h-16 max-w-6xl items-center px-4">
          <Link
            to="/"
            className="text-primary text-lg font-bold tracking-tight"
          >
            <TuniShopLogo />
          </Link>
        </div>
      </header>

      <main className="mx-auto w-full max-w-6xl flex-1 px-4 py-8">
        <Outlet />
      </main>

      <footer className="text-muted-foreground border-t">
        <div className="mx-auto max-w-6xl px-4 py-6 text-sm">
          © {new Date().getFullYear()} TUNIshop. Tous droits réservés.
        </div>
      </footer>
    </div>
  )
}

import { useEffect, useState, type FormEvent } from 'react'
import { Link, NavLink, Outlet, useNavigate } from 'react-router'
import {
  CircleUserRound,
  Loader2,
  Search,
  ShoppingCart,
  Store,
} from 'lucide-react'
import { ApiError } from '@/lib/api-client'
import { mediaUrl } from '@/lib/media'
import { cn } from '@/lib/utils'
import { useStorefrontInfo } from '../api/catalogue-api'
import type { StorefrontInfo } from '../api/types'
import { useCartCount } from '../cart/use-cart'
import {
  restoreCustomerSession,
  useCustomerSession,
} from '../customer/customer-session'
import { FooterCategories, footerHeading, footerLink } from './FooterCategories'
import { shopContainer } from './shop-context'
import { usePageViewTracking } from '../analytics/page-views'

/**
 * Storefront frame (Figma "SHOP.CO"): header with the shop's name or logo, menu, search and cart;
 * footer with the shop's links, categories and contact details. Unknown shop: 404 page; closed shop (D25): unavailable page.
 */
export function StorefrontLayout() {
  const info = useStorefrontInfo()

  // The customer's session on this shop, restored from its refresh cookie (if any).
  useEffect(() => {
    restoreCustomerSession()
  }, [])

  useEffect(() => {
    if (info.data) document.title = info.data.name
  }, [info.data])

  // Audience of the shop (D51): one anonymous page view per page opened.
  usePageViewTracking(Boolean(info.data))

  if (info.isPending) {
    return (
      <div
        role="status"
        className="flex min-h-screen items-center justify-center gap-2 text-black/60"
      >
        <Loader2 className="size-5 animate-spin" aria-hidden />
        <span>Chargement…</span>
      </div>
    )
  }

  if (info.isError) {
    return <ShopUnavailable error={info.error} />
  }

  return (
    <div className="flex min-h-screen flex-col bg-white text-black">
      <ShopHeader shop={info.data} />
      <main className="flex-1">
        <Outlet context={info.data} />
      </main>
      <ShopFooter shop={info.data} />
    </div>
  )
}

function ShopUnavailable({ error }: { error: Error }) {
  const status = error instanceof ApiError ? error.status : 0
  const [title, text] =
    status === 404
      ? [
          'Boutique introuvable',
          'Aucune boutique ne correspond à cette adresse.',
        ]
      : status === 503
        ? [
            'Boutique momentanément indisponible',
            'Cette boutique est fermée pour le moment. Revenez un peu plus tard.',
          ]
        : [
            'Impossible d’afficher la boutique',
            error.message || 'Vérifiez votre connexion et réessayez.',
          ]

  return (
    <main className="flex min-h-screen flex-col items-center justify-center gap-4 px-6 text-center">
      <Store className="size-12 text-black/30" aria-hidden />
      <h1 className="text-2xl font-black uppercase">{title}</h1>
      <p className="max-w-md text-black/60">{text}</p>
    </main>
  )
}

const NAV = [
  { to: '/products', label: 'Boutique', end: true },
  { to: '/products?onSale=true', label: 'Promotions' },
  { to: '/products?sort=Newest', label: 'Nouveautés' },
]

function ShopLogo({ shop }: { shop: StorefrontInfo }) {
  return (
    <Link
      to="/"
      className="flex shrink-0 items-center gap-2 text-2xl font-black tracking-tight uppercase md:text-3xl"
    >
      {shop.logoUrl ? (
        <img
          src={mediaUrl(shop.logoUrl)}
          alt=""
          className="size-9 rounded-md object-contain"
        />
      ) : null}
      <span className="max-w-[12ch] truncate md:max-w-[18ch]">{shop.name}</span>
    </Link>
  )
}

function SearchForm({ className }: { className?: string }) {
  const navigate = useNavigate()
  const [text, setText] = useState('')

  const submit = (event: FormEvent) => {
    event.preventDefault()
    const term = text.trim()
    navigate(
      term ? `/products?search=${encodeURIComponent(term)}` : '/products'
    )
  }

  return (
    <form role="search" onSubmit={submit} className={className}>
      <label className="flex h-11 items-center gap-3 rounded-full bg-[#F0F0F0] px-4">
        <Search className="size-5 shrink-0 text-black/40" aria-hidden />
        <span className="sr-only">Rechercher un produit</span>
        <input
          type="search"
          value={text}
          onChange={(event) => setText(event.target.value)}
          placeholder="Rechercher un produit…"
          maxLength={100}
          className="w-full bg-transparent text-sm outline-none placeholder:text-black/40"
        />
      </label>
    </form>
  )
}

function ShopHeader({ shop }: { shop: StorefrontInfo }) {
  const count = useCartCount()
  const session = useCustomerSession()
  const signedIn = session.status === 'authenticated'

  return (
    <header className="sticky top-0 z-30 border-b border-black/10 bg-white">
      <div className={cn(shopContainer, 'flex h-20 items-center gap-6')}>
        <ShopLogo shop={shop} />
        <nav aria-label="Menu de la boutique" className="hidden md:block">
          <ul className="flex gap-6">
            {NAV.map((item) => (
              <li key={item.to}>
                <NavLink
                  to={item.to}
                  end={item.end}
                  className="whitespace-nowrap text-black/80 hover:text-black"
                >
                  {item.label}
                </NavLink>
              </li>
            ))}
          </ul>
        </nav>
        <SearchForm className="hidden flex-1 lg:block" />
        <div className="ml-auto flex items-center gap-2">
          <Link
            to="/cart"
            className="relative inline-flex size-10 items-center justify-center rounded-full hover:bg-black/5"
            aria-label={count > 0 ? `Panier, ${count} article(s)` : 'Panier'}
          >
            <ShoppingCart className="size-6" aria-hidden />
            {count > 0 ? (
              <span className="absolute -top-0.5 -right-0.5 flex h-5 min-w-5 items-center justify-center rounded-full bg-black px-1 text-[11px] font-bold text-white">
                {count > 99 ? '99+' : count}
              </span>
            ) : null}
          </Link>
          <Link
            to={signedIn ? '/account' : '/login'}
            className="inline-flex size-10 items-center justify-center rounded-full hover:bg-black/5"
            aria-label={signedIn ? 'Mon compte' : 'Se connecter'}
            title={
              signedIn ? session.session.customer.fullName : 'Se connecter'
            }
          >
            <CircleUserRound className="size-6" aria-hidden />
          </Link>
        </div>
      </div>
      {/* Phones and tablets: search and menu on their own row. */}
      <div className={cn(shopContainer, 'space-y-3 pb-3 lg:hidden')}>
        <SearchForm />
        <nav aria-label="Menu de la boutique (mobile)" className="md:hidden">
          <ul className="flex gap-5 overflow-x-auto text-sm">
            {NAV.map((item) => (
              <li key={item.to}>
                <NavLink
                  to={item.to}
                  end={item.end}
                  className="whitespace-nowrap"
                >
                  {item.label}
                </NavLink>
              </li>
            ))}
          </ul>
        </nav>
      </div>
    </header>
  )
}

function ShopFooter({ shop }: { shop: StorefrontInfo }) {
  const year = new Date().getFullYear()

  return (
    <footer className="mt-20 bg-[#F0F0F0]">
      <div
        className={cn(
          shopContainer,
          'grid gap-x-10 gap-y-8 py-12 md:grid-cols-2 md:gap-y-10 lg:grid-cols-[minmax(0,1.3fr)_minmax(0,0.8fr)_minmax(0,1.5fr)_minmax(0,1.1fr)]'
        )}
      >
        <div className="min-w-0 space-y-3">
          <p className="text-2xl font-black break-words uppercase">
            {shop.name}
          </p>
          {shop.description ? (
            <p className="max-w-xs text-sm text-black/70">{shop.description}</p>
          ) : null}
        </div>
        <div className="min-w-0">
          <h2 className={cn(footerHeading, 'mb-5')}>Boutique</h2>
          <ul className="text-sm">
            {NAV.map((item) => (
              <li key={item.to} className="pb-3.5">
                <Link to={item.to} className={footerLink}>
                  {item.label}
                </Link>
              </li>
            ))}
          </ul>
        </div>
        <FooterCategories />
        {shop.phone || shop.email || shop.address ? (
          <div className="min-w-0">
            <h2 className={cn(footerHeading, 'mb-5')}>Contact</h2>
            <ul className="text-sm">
              {shop.phone ? (
                <li className="pb-3.5">
                  <a href={`tel:${shop.phone}`} className={footerLink}>
                    {shop.phone}
                  </a>
                </li>
              ) : null}
              {shop.email ? (
                <li className="pb-3.5">
                  <a
                    href={`mailto:${shop.email}`}
                    className={cn(footerLink, 'break-all')}
                  >
                    {shop.email}
                  </a>
                </li>
              ) : null}
              {shop.address ? (
                <li className="pb-3.5 text-black/70">{shop.address}</li>
              ) : null}
            </ul>
          </div>
        ) : null}
      </div>
      <div
        className={cn(
          shopContainer,
          'border-t border-black/10 py-6 text-sm text-black/60'
        )}
      >
        © {year} {shop.name} · Paiement à la livraison · Boutique propulsée par
        TuniShop
      </div>
    </footer>
  )
}

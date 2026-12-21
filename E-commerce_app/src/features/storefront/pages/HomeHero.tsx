import { useEffect, useRef, useState } from 'react'
import { Link } from 'react-router'
import { ArrowRight } from 'lucide-react'
import { mediaUrl } from '@/lib/media'
import { cn } from '@/lib/utils'
import { usePublicProduct, usePublicProducts } from '../api/catalogue-api'
import type { PublicProductListItem, StorefrontInfo } from '../api/types'

const SLIDE_DURATION_MS = 6000

interface Slide {
  id: string
  /** Optional small line above the big title ("Promotions"). */
  kicker?: string
  title: string
  text: string
  action: { label: string; to: string }
  products: PublicProductListItem[]
}

/**
 * Banner at the top of the shop's home page (automatic, D23): the shop's emblem, a large title, a short text,
 * a button, and on each side a photo of one of the shop's own products. A welcome slide (with the newest
 * products' photos) and, when the shop has some, one for its promotions. Shown when the merchant has no slide of their
 * own in the home page editor (D55, see HomeSlides).
 */
export function HomeHero({ shop }: { shop: StorefrontInfo }) {
  const newest = usePublicProducts({ sort: 'Newest', pageSize: 8 })
  const onSale = usePublicProducts({
    onSale: true,
    sort: 'Newest',
    pageSize: 8,
  })

  const slides: Slide[] = [
    {
      id: 'new',
      title: 'Bienvenue chez nous',
      text:
        shop.description ??
        'Découvrez nos derniers produits, livrés partout en Tunisie. Vous payez à la livraison.',
      action: { label: 'Découvrir la boutique', to: '/products' },
      products: withPhoto(newest.data?.items),
    },
  ]
  const sale = withPhoto(onSale.data?.items)
  const bestDiscount = maxDiscount(onSale.data?.items)
  if (sale.length > 0) {
    slides.push({
      id: 'sale',
      kicker: 'Promotions',
      title: bestDiscount ? `Jusqu’à -${bestDiscount} %` : 'Prix réduits',
      text: 'Profitez de prix réduits sur une sélection de nos produits.',
      action: { label: 'Voir les promotions', to: '/products?onSale=true' },
      products: sale,
    })
  }

  const [active, setActive] = useState(0)
  const [paused, setPaused] = useState(false)
  const current = Math.min(active, slides.length - 1)

  // Each slide has its own row of dots under its button; only the visible slide's dots can be used. After a
  // dot is chosen, the focus moves to the same dot of the new slide (the old one becomes inert).
  const dotRefs = useRef(new Map<string, HTMLButtonElement>())
  const focusDot = useRef<number | null>(null)
  const goTo = (index: number) => {
    focusDot.current = index
    setActive(index)
  }
  useEffect(() => {
    if (focusDot.current === null) return
    dotRefs.current.get(`${current}-${focusDot.current}`)?.focus()
    focusDot.current = null
  }, [current])

  // Next slide every few seconds, except while the visitor points at or focuses the banner, or prefers
  // less motion.
  useEffect(() => {
    if (slides.length < 2 || paused) return
    if (window.matchMedia?.('(prefers-reduced-motion: reduce)').matches) return
    const timer = window.setInterval(
      () => setActive((i) => (i + 1) % slides.length),
      SLIDE_DURATION_MS
    )
    return () => window.clearInterval(timer)
  }, [slides.length, paused])

  return (
    <section
      aria-roledescription="carrousel"
      aria-label="À la une"
      className="relative overflow-hidden bg-[#E9EDF0]"
      onMouseEnter={() => setPaused(true)}
      onMouseLeave={() => setPaused(false)}
      onFocus={() => setPaused(true)}
      onBlur={() => setPaused(false)}
    >
      {/* The banner grows with its content (no fixed height): the text, button and dots never overlap. */}
      <div className="relative mx-auto grid max-w-[1440px] md:min-h-[clamp(28rem,40vw,35rem)]">
        {slides.map((slide, index) => {
          const visible = index === current
          return (
            <div
              key={slide.id}
              aria-roledescription="diapositive"
              aria-label={`${index + 1} sur ${slides.length}`}
              aria-hidden={!visible}
              inert={!visible}
              className={cn(
                // Phone: text first, the two photos side by side under it. From tablet: photo | text | photo, the
                // text column keeping at least 22rem so the photos never crowd the button.
                'col-start-1 row-start-1 grid grid-cols-2 transition-opacity duration-700 ease-out md:grid-cols-[minmax(0,1fr)_minmax(22rem,1.5fr)_minmax(0,1fr)]',
                visible ? 'opacity-100' : 'pointer-events-none opacity-0'
              )}
            >
              <HeroPhoto
                product={slide.products[0]}
                side="left"
                eager={index === 0}
              />

              <div className="order-first col-span-2 flex flex-col items-center justify-center px-[clamp(1rem,4vw,2.5rem)] pt-[clamp(2.5rem,6vw,4rem)] pb-[clamp(1.75rem,4vw,2.5rem)] text-center md:order-none md:col-span-1">
                {index === 0 ? (
                  <h1>
                    <ShopEmblem shop={shop} />
                  </h1>
                ) : (
                  <ShopEmblem shop={shop} decorative />
                )}
                <p className="font-display mt-[clamp(1rem,2.5vw,1.5rem)] text-black">
                  {slide.kicker ? (
                    <>
                      <span className="mb-1 block text-[clamp(1.125rem,2vw,1.5rem)] font-normal tracking-[0.25em] text-black/70 uppercase">
                        {slide.kicker}
                      </span>{' '}
                    </>
                  ) : null}
                  <span className="block text-[clamp(2.25rem,4.6vw,3.5rem)] leading-[1.05] font-light tracking-wide text-balance uppercase">
                    {slide.title}
                  </span>
                </p>
                <p className="mt-[clamp(0.75rem,2vw,1.25rem)] max-w-sm text-sm leading-relaxed text-black/60">
                  {slide.text}
                </p>
                {/* Button, then the dots: one centred column with a fixed gap. */}
                <div className="mt-[clamp(1.5rem,3vw,2rem)] flex flex-col items-center gap-[clamp(1rem,2.5vw,1.5rem)]">
                  <Link
                    to={slide.action.to}
                    className="group inline-flex h-12 shrink-0 items-center justify-center gap-2 rounded-full bg-black px-[clamp(1.5rem,3vw,2rem)] text-sm leading-none font-semibold whitespace-nowrap text-white shadow-sm transition hover:bg-black/85 hover:shadow-md focus-visible:ring-2 focus-visible:ring-black focus-visible:ring-offset-2 focus-visible:ring-offset-[#E9EDF0] focus-visible:outline-none active:scale-[0.98]"
                  >
                    <span>{slide.action.label}</span>
                    <ArrowRight
                      className="size-4 shrink-0 transition-transform group-hover:translate-x-0.5"
                      aria-hidden
                    />
                  </Link>

                  {slides.length > 1 ? (
                    <div
                      role="group"
                      aria-label="Choisir une diapositive"
                      className="flex items-center justify-center gap-1"
                    >
                      {slides.map((target, dot) => (
                        <button
                          key={target.id}
                          ref={(element) => {
                            const key = `${index}-${dot}`
                            if (element) dotRefs.current.set(key, element)
                            else dotRefs.current.delete(key)
                          }}
                          type="button"
                          aria-label={`Afficher la diapositive ${dot + 1} : ${target.kicker ? `${target.kicker} ` : ''}${target.title}`}
                          aria-current={dot === current ? 'true' : undefined}
                          onClick={() => goTo(dot)}
                          // 32px tap area around a small dot.
                          className="group/dot grid h-8 min-w-8 place-items-center rounded-full px-1 focus-visible:ring-2 focus-visible:ring-black focus-visible:outline-none"
                        >
                          <span
                            aria-hidden
                            className={cn(
                              'block h-2 rounded-full transition-all duration-300',
                              dot === current
                                ? 'w-6 bg-black'
                                : 'w-2 bg-black/45 group-hover/dot:bg-black/70'
                            )}
                          />
                        </button>
                      ))}
                    </div>
                  ) : null}
                </div>
              </div>

              <HeroPhoto
                product={slide.products[1]}
                side="right"
                eager={index === 0}
              />
            </div>
          )
        })}
      </div>
    </section>
  )
}

/**
 * A product photo on one side of the banner, faded into the background towards the text. The list only has
 * small thumbnails, so the product's full-size photo is loaded (the thumbnail is shown meanwhile).
 * White photo backgrounds melt into the banner colour (multiply).
 */
function HeroPhoto({
  product,
  side,
  eager,
}: {
  product: PublicProductListItem | undefined
  side: 'left' | 'right'
  eager: boolean
}) {
  const details = usePublicProduct(product?.id ?? 0)
  if (!product) return <div aria-hidden className="hidden md:block" />

  const url = details.data?.images[0]?.url ?? product.imageUrl
  return (
    <Link
      to={`/products/${product.id}`}
      tabIndex={-1}
      aria-hidden
      className={cn(
        'relative block h-56 overflow-hidden sm:h-72 md:h-auto',
        side === 'left'
          ? 'md:[mask-image:linear-gradient(to_right,black_65%,transparent)]'
          : 'md:[mask-image:linear-gradient(to_left,black_65%,transparent)]'
      )}
    >
      {url ? (
        <img
          src={mediaUrl(url)}
          alt=""
          loading={eager ? 'eager' : 'lazy'}
          className="size-full object-cover object-center mix-blend-multiply"
        />
      ) : null}
    </Link>
  )
}

/** The shop's logo, or an oval emblem with its name and two leafy branches (drawn here, not an image). */
function ShopEmblem({
  shop,
  decorative = false,
}: {
  shop: StorefrontInfo
  decorative?: boolean
}) {
  if (shop.logoUrl) {
    return (
      <img
        src={mediaUrl(shop.logoUrl)}
        alt={decorative ? '' : shop.name}
        className="mx-auto h-20 max-w-48 object-contain mix-blend-multiply"
      />
    )
  }
  return (
    <span
      aria-hidden={decorative || undefined}
      className="relative mx-auto flex h-28 w-20 items-center justify-center"
    >
      <svg
        viewBox="0 0 80 112"
        aria-hidden
        className="absolute inset-0 size-full text-[#7C9A86]"
        fill="none"
        stroke="currentColor"
        strokeWidth="1"
        strokeLinecap="round"
      >
        <ellipse cx="40" cy="56" rx="30" ry="46" />
        {/* left branch */}
        <path d="M14 92 C 6 72, 6 46, 16 24" />
        <path d="M12 80 q -8 -3 -9 -11 q 8 2 9 11Z" />
        <path d="M9 66 q -7 -5 -6 -13 q 7 4 6 13Z" />
        <path d="M9 52 q -6 -6 -3 -14 q 6 6 3 14Z" />
        <path d="M12 38 q -4 -7 0 -14 q 4 7 0 14Z" />
        {/* right branch */}
        <path d="M66 20 C 76 38, 76 62, 68 84" />
        <path d="M70 32 q 8 2 10 10 q -8 -2 -10 -10Z" />
        <path d="M73 46 q 7 4 7 12 q -7 -4 -7 -12Z" />
        <path d="M73 60 q 6 6 4 14 q -6 -6 -4 -14Z" />
        <path d="M70 74 q 4 7 0 14 q -4 -7 0 -14Z" />
      </svg>
      <span className="relative max-w-14 text-center text-[9px] leading-tight font-medium tracking-[0.2em] break-words text-[#5E7A67] uppercase">
        {shop.name}
      </span>
    </span>
  )
}

function withPhoto(items: PublicProductListItem[] | undefined) {
  return (items ?? []).filter((p) => p.imageUrl !== null).slice(0, 2)
}

/** The largest discount among the products on sale, in whole percent (null when none). */
function maxDiscount(items: PublicProductListItem[] | undefined) {
  let best = 0
  for (const p of items ?? []) {
    if (p.promoPrice !== null && p.price > 0) {
      best = Math.max(best, Math.round((1 - p.promoPrice / p.price) * 100))
    }
  }
  return best > 0 ? best : null
}

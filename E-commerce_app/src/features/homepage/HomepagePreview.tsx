import { ImageOff } from 'lucide-react'
import { useProducts } from '@/features/catalogue/products/products-api'
import { HomeSlides } from '@/features/storefront/pages/HomeSlides'
import { mediaUrl } from '@/lib/media'
import { formatPrice } from '@/lib/money'
import type { HomepageDraft } from './homepage-draft'
import { HOMEPAGE_RULES, type HomepageSectionType } from './homepage-shared'

interface PreviewProduct {
  id: number
  name: string
  imageUrl: string | null
  price: number
  promoPrice: number | null
}

/** Products shown per section in the small preview (the storefront shows up to 8 or 12). */
const PREVIEW_COUNT = 4

/**
 * Small preview of the home page as it will be published (US-072): the visible sections in their order, the real
 * slides, and the products each section will show (active products only, like the storefront).
 */
export function HomepagePreview({
  draft,
  shopName,
}: {
  draft: HomepageDraft
  shopName: string
}) {
  // Newest active products: the start of "Nouveautés", and the promotions among them.
  const catalogue = useProducts({
    sort: 'Newest',
    status: 'Active',
    pageSize: 100,
  })
  const items = catalogue.data?.items ?? []
  const newest: PreviewProduct[] = items
    .slice(0, HOMEPAGE_RULES.automaticSectionSize)
    .map((p) => ({ ...p, imageUrl: p.thumbnailUrl }))
  const promotions: PreviewProduct[] = items
    .filter((p) => p.promoPrice !== null)
    .slice(0, HOMEPAGE_RULES.automaticSectionSize)
    .map((p) => ({ ...p, imageUrl: p.thumbnailUrl }))
  const featured: PreviewProduct[] = draft.featured
    .filter((p) => p.status === 'Active')
    .map((p) => ({ ...p, id: p.productId }))

  const visible = draft.sections.filter((s) => s.isVisible).map((s) => s.type)

  function render(type: HomepageSectionType) {
    switch (type) {
      case 'Slider':
        return draft.slides.length > 0 ? (
          <HomeSlides
            preview
            slides={draft.slides.map((slide) => ({
              key: slide.key,
              imageUrls: slide.images.map((image) => image.url),
              title: slide.title.trim() || null,
              text: slide.text.trim() || null,
              buttonLabel: slide.buttonLabel.trim() || null,
              link: { type: slide.linkType, categoryId: null, productId: null },
              textPosition: slide.textPosition,
              imageFocus: slide.imageFocus,
            }))}
          />
        ) : (
          <div className="flex aspect-[12/4.5] flex-col items-center justify-center bg-[#E9EDF0] px-4 text-center">
            <p className="text-[11px] font-semibold tracking-[0.2em] text-[#5E7A67] uppercase">
              {shopName}
            </p>
            <p className="mt-1 text-[10px] text-black/55">
              Bannière automatique : le nom de la boutique et des photos de vos
              produits.
            </p>
          </div>
        )
      case 'FeaturedProducts':
        return featured.length > 0 ? (
          <MiniSection title="Produits vedettes" products={featured} />
        ) : null
      case 'NewArrivals':
        return (
          <MiniSection
            title="Nouveautés"
            products={newest}
            empty="Les premiers produits arrivent bientôt."
          />
        )
      case 'Promotions':
        return promotions.length > 0 ? (
          <MiniSection title="Promotions" products={promotions} />
        ) : null
    }
  }

  return (
    <div className="overflow-hidden rounded-xl border bg-white shadow-sm">
      <div
        aria-hidden
        className="flex items-center gap-1.5 border-b bg-slate-50 px-3 py-2"
      >
        <span className="size-2 rounded-full bg-slate-300" />
        <span className="size-2 rounded-full bg-slate-300" />
        <span className="size-2 rounded-full bg-slate-300" />
        <span className="ml-2 truncate rounded bg-white px-2 py-0.5 text-[10px] text-slate-500">
          Page d'accueil — {shopName}
        </span>
      </div>
      <div
        aria-label="Aperçu de la page d'accueil"
        role="region"
        className="max-h-[70vh] overflow-y-auto pb-4"
      >
        {visible.length === 0 ? (
          <p className="text-muted-foreground p-6 text-center text-sm">
            Aucune section affichée : la page d'accueil serait vide.
          </p>
        ) : (
          visible.map((type) => (
            <div key={type} data-preview-section={type}>
              {render(type)}
            </div>
          ))
        )}
      </div>
    </div>
  )
}

function MiniSection({
  title,
  products,
  empty,
}: {
  title: string
  products: PreviewProduct[]
  empty?: string
}) {
  return (
    <section className="px-3 pt-5">
      <h3 className="mb-3 text-center text-sm font-black uppercase">{title}</h3>
      {products.length === 0 ? (
        <p className="text-center text-[10px] text-black/55">{empty}</p>
      ) : (
        <ul className="grid grid-cols-4 gap-2">
          {products.slice(0, PREVIEW_COUNT).map((product) => (
            <li key={product.id} className="min-w-0">
              {product.imageUrl ? (
                <img
                  src={mediaUrl(product.imageUrl)}
                  alt=""
                  className="aspect-square w-full rounded-md bg-[#F0EEED] object-cover"
                />
              ) : (
                <span className="flex aspect-square w-full items-center justify-center rounded-md bg-[#F0EEED] text-black/30">
                  <ImageOff className="size-4" aria-hidden />
                </span>
              )}
              <p className="mt-1 truncate text-[10px] font-bold">
                {product.name}
              </p>
              <p className="text-[9px] text-black/70">
                {formatPrice(product.promoPrice ?? product.price)}
              </p>
            </li>
          ))}
        </ul>
      )}
    </section>
  )
}

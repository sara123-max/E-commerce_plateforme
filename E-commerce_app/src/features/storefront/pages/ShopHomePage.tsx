import { Fragment } from 'react'
import { Link } from 'react-router'
import { Button } from '@/components/ui/button'
import {
  DEFAULT_SECTIONS,
  HOMEPAGE_RULES,
  type HomepageSectionType,
} from '@/features/homepage/homepage-shared'
import { cn } from '@/lib/utils'
import {
  usePublicCategories,
  usePublicHomepage,
  usePublicProducts,
} from '../api/catalogue-api'
import type { PublicHomepageSlide } from '../api/types'
import { ProductGrid } from '../components/ProductCard'
import { shopContainer, useShop } from '../layout/shop-context'
import { CategoryMarquee } from './CategoryMarquee'
import { HomeHero } from './HomeHero'
import { HomeSlides } from './HomeSlides'

/**
 * Home page of the shop (US-040, D55): the sections the merchant chose, in their order — their banner (or the
 * automatic one when they have no slide), their featured products, the newest products and the promotions. A shop
 * that never published its home page (or when the page cannot be read) shows the automatic page of D23.
 * The categories' scrolling line follows the banner.
 */
export function ShopHomePage() {
  const shop = useShop()
  const homepage = usePublicHomepage()

  if (homepage.isPending) {
    // Keeps the banner's place while the page is read (no automatic banner flashing before the merchant's own).
    return (
      <div
        role="status"
        aria-label="Chargement de la page d'accueil"
        className="min-h-[22rem] animate-pulse bg-[#E9EDF0] sm:aspect-[12/5] sm:min-h-0 lg:aspect-[12/4.5]"
      />
    )
  }

  const page = homepage.data
  const sections: HomepageSectionType[] = page?.sections ?? DEFAULT_SECTIONS
  const sliderShown = sections.includes('Slider')

  return (
    <>
      {sliderShown ? null : <Categories className="pt-10" />}

      {sections.map((section) => (
        <Fragment key={section}>
          {section === 'Slider' ? (
            <>
              <Banner slides={page?.slides ?? []} shop={shop} />
              <Categories className="pt-12" />
            </>
          ) : section === 'FeaturedProducts' ? (
            page && page.featuredProducts.length > 0 ? (
              <HomeSection
                title="Produits vedettes"
                link="/products"
                loading={false}
                products={page.featuredProducts}
              />
            ) : null
          ) : section === 'NewArrivals' ? (
            <NewArrivals />
          ) : section === 'Promotions' ? (
            <Promotions />
          ) : null}
        </Fragment>
      ))}
    </>
  )
}

function Banner({
  slides,
  shop,
}: {
  slides: PublicHomepageSlide[]
  shop: ReturnType<typeof useShop>
}) {
  if (slides.length === 0) return <HomeHero shop={shop} />
  return (
    <HomeSlides
      slides={slides.map((slide, index) => ({
        ...slide,
        key: `${index}-${slide.imageUrl}`,
        imageUrls: slide.images?.length
          ? slide.images.map((image) => image.url)
          : [slide.imageUrl],
      }))}
    />
  )
}

function Categories({ className }: { className: string }) {
  const categories = usePublicCategories()
  const top = (categories.data ?? []).filter((c) => c.parentId === null)
  return (
    <div className={cn(shopContainer, className)}>
      <CategoryMarquee categories={top} />
    </div>
  )
}

function NewArrivals() {
  const newest = usePublicProducts({
    sort: 'Newest',
    pageSize: HOMEPAGE_RULES.automaticSectionSize,
  })
  return (
    <HomeSection
      title="Nouveautés"
      link="/products?sort=Newest"
      loading={newest.isPending}
      products={newest.data?.items}
      empty="Les premiers produits arrivent bientôt."
    />
  )
}

function Promotions() {
  const onSale = usePublicProducts({
    onSale: true,
    sort: 'Newest',
    pageSize: HOMEPAGE_RULES.automaticSectionSize,
  })
  if (!onSale.data || onSale.data.items.length === 0) return null
  return (
    <HomeSection
      title="Promotions"
      link="/products?onSale=true"
      loading={false}
      products={onSale.data.items}
    />
  )
}

function HomeSection({
  title,
  link,
  loading,
  products,
  empty,
}: {
  title: string
  link: string
  loading: boolean
  products: Parameters<typeof ProductGrid>[0]['products'] | undefined
  empty?: string
}) {
  return (
    <section className={cn(shopContainer, 'pt-16')}>
      <h2 className="mb-10 text-center text-3xl font-black uppercase md:text-5xl">
        {title}
      </h2>
      {loading ? (
        <p className="text-center text-black/60">Chargement…</p>
      ) : products && products.length > 0 ? (
        <>
          <ProductGrid products={products} />
          <div className="mt-10 text-center">
            <Button
              asChild
              variant="outline"
              className="h-12 rounded-full px-14 text-base"
            >
              <Link to={link}>Voir tout</Link>
            </Button>
          </div>
        </>
      ) : (
        <p className="text-center text-black/60">{empty}</p>
      )}
    </section>
  )
}

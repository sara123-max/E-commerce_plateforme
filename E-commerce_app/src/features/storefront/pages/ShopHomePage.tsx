import { Link } from 'react-router'
import { Button } from '@/components/ui/button'
import { cn } from '@/lib/utils'
import { usePublicCategories, usePublicProducts } from '../api/catalogue-api'
import { ProductGrid } from '../components/ProductCard'
import { shopContainer, useShop } from '../layout/shop-context'
import { CategoryMarquee } from './CategoryMarquee'
import { HomeHero } from './HomeHero'

/**
 * Automatic home page (D23): a banner with the shop's emblem and two of its product photos (HomeHero),
 * its categories on a scrolling line (CategoryMarquee), the newest products and the products on promotion (the categories are also in the footer). The homepage editor (US-072) comes later.
 */
export function ShopHomePage() {
  const shop = useShop()
  const newest = usePublicProducts({ sort: 'Newest', pageSize: 8 })
  const onSale = usePublicProducts({
    onSale: true,
    sort: 'Newest',
    pageSize: 4,
  })

  const categories = usePublicCategories()

  const topCategories = (categories.data ?? []).filter(
    (c) => c.parentId === null
  )

  return (
    <>
      <HomeHero shop={shop} />

      <div className={cn(shopContainer, 'pt-12')}>
        <CategoryMarquee categories={topCategories} />
      </div>

      <HomeSection
        title="Nouveautés"
        link="/products?sort=Newest"
        loading={newest.isPending}
        products={newest.data?.items}
        empty="Les premiers produits arrivent bientôt."
      />

      {onSale.data && onSale.data.items.length > 0 ? (
        <HomeSection
          title="Promotions"
          link="/products?onSale=true"
          loading={false}
          products={onSale.data.items}
        />
      ) : null}
    </>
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

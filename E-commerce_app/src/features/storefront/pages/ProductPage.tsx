import { useState } from 'react'
import { Link, useParams } from 'react-router'
import { ChevronRight, Loader2 } from 'lucide-react'
import { Button } from '@/components/ui/button'
import { ApiError } from '@/lib/api-client'
import { mediaUrl } from '@/lib/media'
import { cn } from '@/lib/utils'
import { usePublicProduct } from '../api/catalogue-api'
import type { PublicProduct, PublicVariant } from '../api/types'
import { useAddToCart } from '../cart/use-cart'
import { Price } from '../components/Price'
import { ProductImage } from '../components/ProductImage'
import { QuantityStepper } from '../components/QuantityStepper'
import { MAX_QUANTITY } from '../cart/local-cart'
import { shopContainer } from '../layout/shop-context'
import { ShopPageNotFound } from './ShopPageNotFound'

/** Product page (US-042, Figma "One Life Graphic T-shirt"): photos, price, options, stock, add to cart. */
export function ProductPage() {
  const { productId } = useParams()
  const id = Number(productId)
  const product = usePublicProduct(id)

  if (
    !Number.isInteger(id) ||
    id <= 0 ||
    (product.error instanceof ApiError && product.error.status === 404)
  ) {
    return (
      <ShopPageNotFound
        title="Produit introuvable"
        text="Ce produit n’existe pas ou n’est plus en vente."
      />
    )
  }

  if (product.isPending) {
    return (
      <div
        role="status"
        className="flex items-center justify-center gap-2 py-24 text-black/60"
      >
        <Loader2 className="size-5 animate-spin" aria-hidden />
        Chargement…
      </div>
    )
  }

  if (product.isError) {
    return (
      <p role="alert" className="py-24 text-center text-black/60">
        {product.error.message}
      </p>
    )
  }

  // Keyed by product: going to another product starts with a fresh choice.
  return <ProductDetails key={product.data.id} product={product.data} />
}

function ProductDetails({ product }: { product: PublicProduct }) {
  const hasVariants = product.variants.length > 0
  const [imageIndex, setImageIndex] = useState(0)
  const [variant, setVariant] = useState<PublicVariant | null>(
    // A single option is chosen for the customer.
    product.variants.length === 1 ? product.variants[0] : null
  )
  const [quantity, setQuantity] = useState(1)
  const { add: addToCart, pending: adding } = useAddToCart()

  const image = product.images[imageIndex] ?? product.images[0]
  const available = hasVariants ? (variant?.available ?? 0) : product.available
  const soldOut = hasVariants
    ? product.variants.every((v) => v.available <= 0)
    : product.available <= 0

  const onAdd = async () => {
    if (hasVariants && !variant) return
    const added = await addToCart({
      productId: product.id,
      variantId: variant?.id ?? null,
      quantity,
      available,
      name: variant ? `${product.name} — ${variant.label}` : product.name,
    })
    if (added) setQuantity(1)
  }

  return (
    <div className={cn(shopContainer, 'py-6')}>
      <nav
        aria-label="Fil d’Ariane"
        className="mb-6 flex flex-wrap items-center gap-1 text-sm text-black/60"
      >
        <Link to="/" className="hover:text-black">
          Accueil
        </Link>
        <ChevronRight className="size-4" aria-hidden />
        <Link to="/products" className="hover:text-black">
          Boutique
        </Link>
        {product.categoryId && product.categoryName ? (
          <>
            <ChevronRight className="size-4" aria-hidden />
            <Link
              to={`/products?categoryId=${product.categoryId}`}
              className="hover:text-black"
            >
              {product.categoryName}
            </Link>
          </>
        ) : null}
        <ChevronRight className="size-4" aria-hidden />
        <span className="text-black" aria-current="page">
          {product.name}
        </span>
      </nav>

      <div className="grid gap-8 lg:grid-cols-2 lg:gap-10">
        <div className="flex flex-col-reverse gap-3 md:flex-row">
          {product.images.length > 1 ? (
            <ul
              className="flex gap-3 md:flex-col"
              aria-label="Photos du produit"
            >
              {product.images.map((img, index) => (
                <li key={img.url}>
                  <button
                    type="button"
                    onClick={() => setImageIndex(index)}
                    aria-label={`Photo ${index + 1}`}
                    aria-pressed={index === imageIndex}
                    className={cn(
                      'block size-20 overflow-hidden rounded-2xl border-2 bg-[#F0EEED] md:size-28',
                      index === imageIndex
                        ? 'border-black'
                        : 'border-transparent'
                    )}
                  >
                    <img
                      src={mediaUrl(img.thumbnailUrl)}
                      alt=""
                      className="size-full object-cover"
                    />
                  </button>
                </li>
              ))}
            </ul>
          ) : null}
          <ProductImage
            url={image?.url ?? null}
            alt={product.name}
            className="flex-1"
          />
        </div>

        <div>
          <h1 className="text-3xl leading-tight font-black uppercase md:text-4xl">
            {product.name}
          </h1>
          <Price
            price={variant?.price ?? product.price}
            promoPrice={variant ? null : product.promoPrice}
            size="lg"
            className="mt-4"
          />
          {product.shortDescription ? (
            <p className="mt-4 text-black/60">{product.shortDescription}</p>
          ) : null}

          {hasVariants ? (
            <fieldset className="mt-6 border-t border-black/10 pt-6">
              <legend className="mb-3 text-black/60">
                Choisissez une option
              </legend>
              <div className="flex flex-wrap gap-2">
                {product.variants.map((v) => (
                  <button
                    key={v.id}
                    type="button"
                    onClick={() => {
                      setVariant(v)
                      setQuantity(1)
                    }}
                    disabled={v.available <= 0}
                    aria-pressed={variant?.id === v.id}
                    className={cn(
                      'rounded-full px-5 py-2.5 text-sm transition-colors disabled:cursor-not-allowed disabled:line-through disabled:opacity-40',
                      variant?.id === v.id
                        ? 'bg-black text-white'
                        : 'bg-[#F0F0F0] hover:bg-black/10'
                    )}
                  >
                    {v.label}
                  </button>
                ))}
              </div>
            </fieldset>
          ) : null}

          <p className="mt-6 text-sm" aria-live="polite">
            {soldOut ? (
              <span className="font-medium text-[#FF3333]">
                Rupture de stock
              </span>
            ) : hasVariants && !variant ? (
              <span className="text-black/60">
                Choisissez une option pour voir la disponibilité.
              </span>
            ) : available <= 0 ? (
              <span className="font-medium text-[#FF3333]">
                Cette option est en rupture de stock
              </span>
            ) : available <= 5 ? (
              <span className="font-medium text-amber-700">
                Plus que {available} en stock
              </span>
            ) : (
              <span className="text-green-700">En stock</span>
            )}
          </p>

          <div className="mt-6 flex gap-3 border-t border-black/10 pt-6">
            <QuantityStepper
              value={quantity}
              onChange={setQuantity}
              max={Math.max(1, Math.min(available, MAX_QUANTITY))}
              disabled={soldOut || available <= 0}
            />
            <Button
              type="button"
              onClick={onAdd}
              disabled={
                adding || soldOut || (hasVariants && !variant) || available <= 0
              }
              className="h-11 flex-1 rounded-full bg-black text-base text-white hover:bg-black/80"
            >
              Ajouter au panier
            </Button>
          </div>
          <p className="mt-4 text-sm text-black/60">Paiement à la livraison.</p>
        </div>
      </div>

      {product.description ? (
        <section className="mt-14 border-t border-black/10 pt-8">
          <h2 className="mb-4 text-xl font-bold">Description</h2>
          <p className="max-w-3xl whitespace-pre-line text-black/70">
            {product.description}
          </p>
        </section>
      ) : null}
    </div>
  )
}

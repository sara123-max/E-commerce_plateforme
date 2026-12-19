import { Link } from 'react-router'
import type { PublicProductListItem } from '../api/types'
import { Price } from './Price'
import { ProductImage } from './ProductImage'

/** A product of the catalogue (Figma card: photo, name, price). */
export function ProductCard({ product }: { product: PublicProductListItem }) {
  return (
    <Link
      to={`/products/${product.id}`}
      className="group focus-visible:ring-ring/50 block rounded-2xl outline-none focus-visible:ring-3"
    >
      <div className="relative">
        <ProductImage
          url={product.imageUrl}
          alt={product.name}
          className="transition-transform group-hover:scale-[1.02]"
        />
        {!product.inStock ? (
          <span className="absolute top-3 left-3 rounded-full bg-black px-3 py-1 text-xs font-medium text-white">
            Rupture de stock
          </span>
        ) : null}
      </div>
      <h3 className="mt-3 line-clamp-2 font-bold">{product.name}</h3>
      <Price
        price={product.price}
        promoPrice={product.promoPrice}
        className="mt-1"
      />
    </Link>
  )
}

/** Grid of product cards (2 columns on phones, 4 on large screens). */
export function ProductGrid({
  products,
}: {
  products: PublicProductListItem[]
}) {
  return (
    <ul className="grid grid-cols-2 gap-x-4 gap-y-8 lg:grid-cols-3 xl:grid-cols-4">
      {products.map((product) => (
        <li key={product.id}>
          <ProductCard product={product} />
        </li>
      ))}
    </ul>
  )
}

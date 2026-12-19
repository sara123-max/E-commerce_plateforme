import { formatPrice } from '@/lib/money'
import { cn } from '@/lib/utils'

/** "-20 %" from a price and its promotional price. */
function discountPercent(price: number, promoPrice: number): number {
  return Math.round((1 - promoPrice / price) * 100)
}

/**
 * Figma price: the price paid in bold; with a promotion, the old price struck through and a red
 * "-20 %" badge.
 */
export function Price({
  price,
  promoPrice,
  size = 'md',
  className,
}: {
  price: number
  promoPrice?: number | null
  size?: 'md' | 'lg'
  className?: string
}) {
  const onSale =
    promoPrice !== null && promoPrice !== undefined && promoPrice < price
  const paid = onSale ? promoPrice : price

  return (
    <div className={cn('flex flex-wrap items-center gap-2', className)}>
      <span
        className={cn(
          'font-bold',
          size === 'lg' ? 'text-2xl md:text-3xl' : 'text-lg'
        )}
      >
        {formatPrice(paid)}
      </span>
      {onSale ? (
        <>
          <span
            className={cn(
              'font-bold text-black/40 line-through',
              size === 'lg' ? 'text-2xl md:text-3xl' : 'text-lg'
            )}
          >
            <span className="sr-only">Au lieu de </span>
            {formatPrice(price)}
          </span>
          <span className="rounded-full bg-[#FF3333]/10 px-2.5 py-0.5 text-xs font-medium text-[#FF3333]">
            -{discountPercent(price, promoPrice)} %
          </span>
        </>
      ) : null}
    </div>
  )
}

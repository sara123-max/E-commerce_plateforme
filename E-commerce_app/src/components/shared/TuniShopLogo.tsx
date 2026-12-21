import { cn } from '@/lib/utils'

/**
 * The TuniShop platform logo: the bag with the rising arrow, and the "TUNIshop" wordmark next to it.
 * `markOnly`: the bag alone (folded sidebar, small places). The image is decorative when the wordmark is shown
 * (the name is read from the text); alone, it carries the name for screen readers.
 */
export function TuniShopLogo({
  markOnly = false,
  className,
  markClassName = 'size-8',
}: {
  markOnly?: boolean
  className?: string
  markClassName?: string
}) {
  return (
    <span className={cn('inline-flex min-w-0 items-center gap-2', className)}>
      <img
        src="/tunishop-logo.png"
        alt={markOnly ? 'TUNIshop' : ''}
        width={64}
        height={64}
        className={cn('shrink-0 object-contain', markClassName)}
      />
      {markOnly ? null : <span className="truncate">TUNIshop</span>}
    </span>
  )
}

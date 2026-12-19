import { ShoppingBag } from 'lucide-react'
import { mediaUrl } from '@/lib/media'
import { cn } from '@/lib/utils'

/** Square product photo on the Figma light grey background; a bag icon when there is no photo. */
export function ProductImage({
  url,
  alt,
  className,
}: {
  url: string | null | undefined
  alt: string
  className?: string
}) {
  return (
    <div
      className={cn(
        'flex aspect-square items-center justify-center overflow-hidden rounded-2xl bg-[#F0EEED]',
        className
      )}
    >
      {url ? (
        <img
          src={mediaUrl(url)}
          alt={alt}
          loading="lazy"
          className="size-full object-cover"
        />
      ) : (
        <ShoppingBag className="size-10 text-black/20" aria-hidden />
      )}
    </div>
  )
}

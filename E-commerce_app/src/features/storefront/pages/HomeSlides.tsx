import { useEffect, useState } from 'react'
import { Link } from 'react-router'
import { ArrowRight } from 'lucide-react'
import {
  homepageLinkHref,
  imageFocusPositions,
  type HomepageImageFocus,
  type HomepageLink,
  type HomepageTextPosition,
} from '@/features/homepage/homepage-shared'
import { mediaUrl } from '@/lib/media'
import { cn } from '@/lib/utils'

const SLIDE_DURATION_MS = 6000

/** A slide as the banner draws it (the storefront's slides, or the editor's draft in the preview). */
export interface HomeSlide {
  key: string
  /** One image, or 2 or 3 shown side by side (collage, D55). */
  imageUrls: string[]
  title: string | null
  text: string | null
  buttonLabel: string | null
  link: HomepageLink | null
  textPosition: HomepageTextPosition
  /** The part of the images kept when the banner crops them (centre by default). */
  imageFocus?: HomepageImageFocus
}

/**
 * Where the text block sits (D55), from the tablet size up. On phones the text is always at the bottom of the image,
 * aligned the same way. The shade follows the text so it stays readable on any photo.
 */
const placements: Record<
  HomepageTextPosition,
  {
    row: string
    block: string
    inset: string
    previewInset: string
    shade: string
  }
> = {
  FarLeft: {
    row: 'justify-start',
    block: 'items-start text-left',
    inset: 'sm:pr-6 sm:pl-[clamp(1rem,3vw,2.5rem)]',
    previewInset: 'px-3',
    shade: 'sm:bg-gradient-to-r',
  },
  Left: {
    row: 'justify-start',
    block: 'items-start text-left',
    inset: 'sm:pr-6 sm:pl-[clamp(2rem,9vw,9rem)]',
    previewInset: 'pr-3 pl-[9%]',
    shade: 'sm:bg-gradient-to-r',
  },
  Center: {
    row: 'justify-center',
    block: 'items-center text-center',
    inset: 'sm:px-[clamp(1.5rem,8vw,8rem)]',
    previewInset: 'px-6',
    shade: 'sm:bg-none sm:bg-black/35',
  },
  Right: {
    row: 'justify-end',
    block: 'items-end text-right',
    inset: 'sm:pr-[clamp(2rem,9vw,9rem)] sm:pl-6',
    previewInset: 'pr-[9%] pl-3',
    shade: 'sm:bg-gradient-to-l',
  },
  FarRight: {
    row: 'justify-end',
    block: 'items-end text-right',
    inset: 'sm:pr-[clamp(1rem,3vw,2.5rem)] sm:pl-6',
    previewInset: 'px-3',
    shade: 'sm:bg-gradient-to-l',
  },
}

/**
 * Long words (an address, a word without spaces) wrap instead of leaving the banner: the line never gets wider
 * than the text block, and a word longer than the line is cut.
 */
const wrap = 'max-w-full min-w-0 break-words'

/**
 * The merchant's banner (D55): their images in large, with an optional title, text and button placed where they
 * chose (far left … far right). The text sits on a soft dark shade so it stays readable on any photo; long texts
 * wrap and are cut after a few lines, and a long button label is shortened, so nothing overflows. Several slides
 * change every few seconds, except while the visitor points at or focuses the banner, or prefers less motion.
 *
 * `preview`: drawn inside the dashboard editor: smaller, no automatic change, and the button is not a link.
 */
export function HomeSlides({
  slides,
  preview = false,
}: {
  slides: HomeSlide[]
  preview?: boolean
}) {
  const [active, setActive] = useState(0)
  const [paused, setPaused] = useState(false)
  const current = Math.min(active, Math.max(slides.length - 1, 0))

  useEffect(() => {
    if (preview || slides.length < 2 || paused) return
    if (window.matchMedia?.('(prefers-reduced-motion: reduce)').matches) return
    const timer = window.setInterval(
      () => setActive((i) => (i + 1) % slides.length),
      SLIDE_DURATION_MS
    )
    return () => window.clearInterval(timer)
  }, [preview, slides.length, paused])

  if (slides.length === 0) return null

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
      <div
        className={cn(
          'relative grid grid-cols-1',
          preview
            ? 'aspect-[12/4.5]'
            : 'min-h-[22rem] sm:aspect-[12/5] sm:min-h-0 lg:aspect-[12/4.5]'
        )}
      >
        {slides.map((slide, index) => {
          const visible = index === current
          const hasText = Boolean(
            slide.title || slide.text || slide.buttonLabel
          )
          const place = placements[slide.textPosition] ?? placements.Left
          return (
            <div
              key={slide.key}
              aria-roledescription="diapositive"
              aria-label={`${index + 1} sur ${slides.length}`}
              aria-hidden={!visible}
              inert={!visible}
              className={cn(
                'relative col-start-1 row-start-1 min-w-0 overflow-hidden transition-opacity duration-700 ease-out',
                visible ? 'opacity-100' : 'pointer-events-none opacity-0'
              )}
            >
              {/* One image fills the banner; a collage puts its images side by side, with a thin white line between. */}
              <div
                className="absolute inset-0 grid grid-rows-1 gap-0.5 bg-white"
                style={{
                  gridTemplateColumns: `repeat(${Math.max(slide.imageUrls.length, 1)}, minmax(0, 1fr))`,
                }}
              >
                {slide.imageUrls.map((url, place) => (
                  <img
                    key={`${place}-${url}`}
                    src={mediaUrl(url)}
                    alt={
                      hasText
                        ? ''
                        : slide.imageUrls.length > 1
                          ? `Bannière ${index + 1}, image ${place + 1}`
                          : `Bannière ${index + 1}`
                    }
                    loading={index === 0 ? 'eager' : 'lazy'}
                    className="size-full min-w-0 object-cover"
                    style={{
                      objectPosition:
                        imageFocusPositions[slide.imageFocus ?? 'Center'],
                    }}
                  />
                ))}
              </div>
              {hasText ? (
                <div
                  data-text-position={slide.textPosition}
                  className={cn(
                    'relative flex size-full items-end bg-gradient-to-t from-black/60 via-black/25 to-transparent sm:items-center sm:from-black/55 sm:via-black/20',
                    place.row,
                    place.shade,
                    preview
                      ? cn('py-4', place.previewInset)
                      : cn('px-5 pt-10 pb-14 sm:py-10', place.inset)
                  )}
                >
                  <div
                    className={cn(
                      'flex min-w-0 flex-col text-white',
                      place.block,
                      preview ? 'max-w-[60%]' : 'w-full max-w-xl'
                    )}
                  >
                    {slide.title ? (
                      index === 0 && !preview ? (
                        <h1 className={titleClass(preview)}>{slide.title}</h1>
                      ) : (
                        <p className={titleClass(preview)}>{slide.title}</p>
                      )
                    ) : null}
                    {slide.text ? (
                      <p
                        className={cn(
                          'text-white/85',
                          wrap,
                          preview
                            ? 'mt-1 line-clamp-2 text-[10px] leading-snug'
                            : 'mt-3 line-clamp-4 text-sm leading-relaxed md:text-base'
                        )}
                      >
                        {slide.text}
                      </p>
                    ) : null}
                    {slide.buttonLabel && slide.link ? (
                      <SlideButton
                        label={slide.buttonLabel}
                        to={homepageLinkHref(slide.link)}
                        preview={preview}
                      />
                    ) : null}
                  </div>
                </div>
              ) : null}
            </div>
          )
        })}

        {slides.length > 1 ? (
          <div
            role="group"
            aria-label="Choisir une diapositive"
            className={cn(
              'absolute inset-x-0 flex items-center justify-center gap-1',
              preview ? 'bottom-1' : 'bottom-3'
            )}
          >
            {slides.map((slide, dot) => (
              <button
                key={slide.key}
                type="button"
                aria-label={`Afficher la diapositive ${dot + 1}${slide.title ? ` : ${slide.title}` : ''}`}
                aria-current={dot === current ? 'true' : undefined}
                onClick={() => setActive(dot)}
                className={cn(
                  'group/dot grid place-items-center rounded-full px-1 focus-visible:ring-2 focus-visible:ring-white focus-visible:outline-none',
                  preview ? 'h-4 min-w-4' : 'h-8 min-w-8'
                )}
              >
                <span
                  aria-hidden
                  className={cn(
                    'block rounded-full shadow transition-all duration-300',
                    preview ? 'h-1' : 'h-2',
                    dot === current
                      ? cn('bg-white', preview ? 'w-3' : 'w-6')
                      : cn(
                          'bg-white/60 group-hover/dot:bg-white/85',
                          preview ? 'w-1' : 'w-2'
                        )
                  )}
                />
              </button>
            ))}
          </div>
        ) : null}
      </div>
    </section>
  )
}

function titleClass(preview: boolean) {
  return cn(
    'font-display leading-[1.05] font-light tracking-wide text-balance uppercase',
    wrap,
    preview
      ? 'line-clamp-2 text-base'
      : 'line-clamp-3 text-[clamp(2rem,4.6vw,3.5rem)]'
  )
}

function SlideButton({
  label,
  to,
  preview,
}: {
  label: string
  to: string
  preview: boolean
}) {
  // A long label is shortened with "…" rather than widening the button past the banner.
  const className = cn(
    'group inline-flex max-w-full min-w-0 items-center justify-center gap-2 rounded-full bg-white font-semibold whitespace-nowrap text-black shadow-sm transition',
    preview
      ? 'mt-2 h-5 px-2.5 text-[9px]'
      : 'mt-6 h-12 px-7 text-sm hover:bg-white/90 hover:shadow-md focus-visible:ring-2 focus-visible:ring-white focus-visible:ring-offset-2 focus-visible:ring-offset-black/40 focus-visible:outline-none active:scale-[0.98]'
  )
  if (preview) {
    return (
      <span className={className}>
        <span className="truncate">{label}</span>
      </span>
    )
  }
  return (
    <Link to={to} className={className} title={label}>
      <span className="truncate">{label}</span>
      <ArrowRight
        className="size-4 shrink-0 transition-transform group-hover:translate-x-0.5"
        aria-hidden
      />
    </Link>
  )
}

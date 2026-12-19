import type { CSSProperties } from 'react'
import { Link } from 'react-router'
import { cn } from '@/lib/utils'
import type { PublicCategory } from '../api/types'

/** Pills per copy of the list, at least: one copy must be wider than the screen, or a blank gap shows. */
const MIN_PILLS_PER_COPY = 10
/** Seconds per pill: the strip moves at the same calm speed whatever the number of categories. */
const SECONDS_PER_PILL = 3.5

/**
 * The shop's main categories on one line that scrolls by itself, in a loop (home page).
 * The track holds the list twice; moving it by -50% brings the second copy exactly where the first one was, so
 * the loop never jumps. It stops while the visitor points at it or uses the keyboard in it. With "reduce
 * motion", it does not move: the single line can be scrolled by hand instead.
 * Only the first list is read by screen readers and reached with the Tab key; the copies are hidden from them
 * but stay clickable (the moving strip often shows a copy under the pointer).
 */
export function CategoryMarquee({
  categories,
}: {
  categories: PublicCategory[]
}) {
  if (categories.length === 0) return null

  const repeat = Math.max(1, Math.ceil(MIN_PILLS_PER_COPY / categories.length))
  const duration = `${categories.length * repeat * SECONDS_PER_PILL}s`

  return (
    <section
      aria-labelledby="home-categories"
      className={cn(
        'group overflow-hidden py-1',
        // Soft fade on both edges.
        '[mask-image:linear-gradient(to_right,transparent,black_7%,black_93%,transparent)]',
        'motion-reduce:overflow-x-auto motion-reduce:[mask-image:none]'
      )}
    >
      <h2 id="home-categories" className="sr-only">
        Catégories
      </h2>
      <div
        className="animate-marquee flex w-max group-focus-within:[animation-play-state:paused] group-hover:[animation-play-state:paused] motion-reduce:animate-none"
        style={{ '--marquee-duration': duration } as CSSProperties}
      >
        <PillRow categories={categories} repeat={repeat} copy={false} />
        <PillRow categories={categories} repeat={repeat} copy />
      </div>
    </section>
  )
}

function PillRow({
  categories,
  repeat,
  copy,
}: {
  categories: PublicCategory[]
  repeat: number
  copy: boolean
}) {
  return (
    // pr-3 = the gap: the space after the last pill equals the space between pills, so both halves are equal.
    <ul
      aria-hidden={copy || undefined}
      className={cn('flex shrink-0 gap-3 pr-3', copy && 'motion-reduce:hidden')}
    >
      {Array.from({ length: repeat }, (_, round) =>
        categories.map((category) => {
          const filler = round > 0
          const hidden = copy || filler
          return (
            <li
              key={`${round}-${category.id}`}
              aria-hidden={filler || undefined}
              className={cn('shrink-0', filler && 'motion-reduce:hidden')}
            >
              <Link
                to={`/products?categoryId=${category.id}`}
                // Copies: clickable, but skipped by the Tab key (screen readers ignore them via aria-hidden).
                tabIndex={hidden ? -1 : undefined}
                className="inline-flex rounded-full border border-black/15 px-7 py-3 text-lg whitespace-nowrap transition-colors hover:bg-black hover:text-white focus-visible:ring-2 focus-visible:ring-black focus-visible:ring-offset-2 focus-visible:outline-none"
              >
                {category.name}
              </Link>
            </li>
          )
        })
      ).flat()}
    </ul>
  )
}

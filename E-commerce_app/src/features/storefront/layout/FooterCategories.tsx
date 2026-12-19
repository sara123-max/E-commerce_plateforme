import { useId, useState } from 'react'
import { Link } from 'react-router'
import { ChevronDown } from 'lucide-react'
import { cn } from '@/lib/utils'
import { usePublicCategories } from '../api/catalogue-api'

/** Footer link: readable grey, black on hover with an underline that grows from the left. */
export const footerLink =
  'bg-linear-to-r from-current to-current bg-[length:0%_1px] bg-left-bottom bg-no-repeat pb-0.5 text-black/70 transition-[color,background-size] duration-300 hover:bg-[length:100%_1px] hover:text-black focus-visible:bg-[length:100%_1px] focus-visible:text-black focus-visible:outline-none'

export const footerHeading =
  'text-xs font-semibold tracking-[0.2em] text-black uppercase'

/**
 * The shop's main categories as a footer column (alphabetical; two balanced columns on large screens when
 * there are many). On phones the list folds into an accordion under its "Catégories" button.
 * The names are the ones the merchant typed in the dashboard (Catégories).
 */
export function FooterCategories() {
  const categories = usePublicCategories()
  const [open, setOpen] = useState(false)
  const listId = useId()

  const top = (categories.data ?? [])
    .filter((c) => c.parentId === null)
    .sort((a, b) => a.name.localeCompare(b.name, 'fr', { sensitivity: 'base' }))

  if (top.length === 0) return null

  return (
    <nav aria-label="Catégories de la boutique" className="min-w-0">
      <h2>
        {/* Phones: a button opens and closes the list. */}
        <button
          type="button"
          aria-expanded={open}
          aria-controls={listId}
          onClick={() => setOpen((value) => !value)}
          className={cn(
            footerHeading,
            'flex w-full items-center justify-between border-y border-black/10 py-4 focus-visible:ring-2 focus-visible:ring-black focus-visible:outline-none md:hidden'
          )}
        >
          Catégories
          <ChevronDown
            aria-hidden
            className={cn(
              'size-4 transition-transform duration-300',
              open && 'rotate-180'
            )}
          />
        </button>
        {/* Larger screens: a plain heading, the list always shown. */}
        <span className={cn(footerHeading, 'hidden md:mb-5 md:block')}>
          Catégories
        </span>
      </h2>
      <ul
        id={listId}
        className={cn(
          'pt-4 text-sm md:block md:pt-0',
          top.length > 5 && 'lg:columns-2 lg:gap-x-10',
          open ? 'block' : 'hidden'
        )}
      >
        {top.map((category) => (
          <li key={category.id} className="break-inside-avoid pb-3.5">
            <Link
              to={`/products?categoryId=${category.id}`}
              className={cn(footerLink, 'break-words')}
            >
              {category.name}
            </Link>
          </li>
        ))}
      </ul>
    </nav>
  )
}

import { ChevronLeft, ChevronRight } from 'lucide-react'
import { cn } from '@/lib/utils'
import { pageItems } from '@/lib/page-items'

/** Figma pagination: "Affichage de 1 à 20 sur 56" and numbered pages. */
export function Pagination({
  page,
  pageSize,
  total,
  totalPages,
  itemLabel,
  onPageChange,
}: {
  page: number
  pageSize: number
  total: number
  totalPages: number
  /** Plural noun of the listed items, e.g. "produits". */
  itemLabel: string
  onPageChange: (page: number) => void
}) {
  if (total === 0) return null
  const first = (page - 1) * pageSize + 1
  const last = Math.min(page * pageSize, total)

  const buttonClass =
    'focus-visible:ring-ring/50 inline-flex size-8 items-center justify-center rounded-md border text-xs font-medium outline-none focus-visible:ring-3 disabled:pointer-events-none disabled:opacity-40'

  return (
    <div className="flex flex-wrap items-center justify-between gap-3 pt-4">
      <p className="text-muted-foreground text-sm">
        Affichage de {first} à {last} sur {total} {itemLabel}
      </p>
      {totalPages > 1 ? (
        <nav aria-label="Pagination" className="flex items-center gap-1.5">
          <button
            type="button"
            className={cn(buttonClass, 'bg-muted/60 border-transparent')}
            onClick={() => onPageChange(page - 1)}
            disabled={page <= 1}
            aria-label="Page précédente"
          >
            <ChevronLeft className="size-4" aria-hidden />
          </button>
          {pageItems(page, totalPages).map((item, index) =>
            item === '…' ? (
              <span
                key={`gap-${index}`}
                className="text-muted-foreground px-1"
                aria-hidden
              >
                …
              </span>
            ) : (
              <button
                key={item}
                type="button"
                className={cn(
                  buttonClass,
                  item === page
                    ? 'bg-primary border-primary text-white'
                    : 'bg-muted/60 hover:bg-muted border-transparent'
                )}
                onClick={() => onPageChange(item)}
                aria-label={`Page ${item}`}
                aria-current={item === page ? 'page' : undefined}
              >
                {item}
              </button>
            )
          )}
          <button
            type="button"
            className={cn(buttonClass, 'bg-muted/60 border-transparent')}
            onClick={() => onPageChange(page + 1)}
            disabled={page >= totalPages}
            aria-label="Page suivante"
          >
            <ChevronRight className="size-4" aria-hidden />
          </button>
        </nav>
      ) : null}
    </div>
  )
}

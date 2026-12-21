import { useState } from 'react'
import { Check, ImageOff, Loader2, Plus, Search } from 'lucide-react'
import { Button } from '@/components/ui/button'
import {
  Dialog,
  DialogContent,
  DialogDescription,
  DialogHeader,
  DialogTitle,
} from '@/components/ui/dialog'
import { Input } from '@/components/ui/input'
import { StatusPill } from '@/components/shared/StatusPill'
import {
  useProducts,
  type ProductListItem,
} from '@/features/catalogue/products/products-api'
import { mediaUrl } from '@/lib/media'
import { formatPrice } from '@/lib/money'

/**
 * Finds a product of the shop by its name. `pickedIds` are shown as already chosen; `canPickMore` false greys the
 * other products (the list is full). The dialog stays open after each choice when `keepOpen` is set (featured
 * products), and closes otherwise (the product of a slide button).
 */
export function ProductPickerDialog({
  open,
  onOpenChange,
  title,
  description,
  pickedIds,
  canPickMore = true,
  keepOpen = false,
  onPick,
}: {
  open: boolean
  onOpenChange: (open: boolean) => void
  title: string
  description: string
  pickedIds: number[]
  canPickMore?: boolean
  keepOpen?: boolean
  onPick: (product: ProductListItem) => void
}) {
  const [search, setSearch] = useState('')
  const products = useProducts({
    search: search.trim() || undefined,
    pageSize: 20,
    sort: 'Newest',
  })

  return (
    <Dialog
      open={open}
      onOpenChange={(next) => {
        if (!next) setSearch('')
        onOpenChange(next)
      }}
    >
      <DialogContent className="sm:max-w-xl">
        <DialogHeader>
          <DialogTitle>{title}</DialogTitle>
          <DialogDescription>{description}</DialogDescription>
        </DialogHeader>

        <div className="relative">
          <Search
            className="text-muted-foreground pointer-events-none absolute top-1/2 left-2.5 size-4 -translate-y-1/2"
            aria-hidden
          />
          <Input
            type="search"
            value={search}
            onChange={(event) => setSearch(event.target.value)}
            placeholder="Rechercher un produit…"
            aria-label="Rechercher un produit"
            className="pl-8"
          />
        </div>

        <div className="-mx-1 max-h-[22rem] overflow-y-auto px-1">
          {products.isPending ? (
            <p
              role="status"
              className="text-muted-foreground flex items-center gap-2 py-6 text-sm"
            >
              <Loader2 className="size-4 animate-spin" aria-hidden />
              Chargement des produits…
            </p>
          ) : products.isError ? (
            <p className="text-destructive py-6 text-sm">
              {products.error.message}
            </p>
          ) : products.data.items.length === 0 ? (
            <p className="text-muted-foreground py-6 text-sm">
              Aucun produit trouvé.
            </p>
          ) : (
            <ul aria-label="Produits" className="divide-y">
              {products.data.items.map((product) => {
                const picked = pickedIds.includes(product.id)
                return (
                  <li
                    key={product.id}
                    className="flex items-center gap-3 py-2.5"
                  >
                    <Thumbnail url={product.thumbnailUrl} />
                    <div className="min-w-0 flex-1">
                      <p className="truncate text-sm font-medium">
                        {product.name}
                      </p>
                      <p className="text-muted-foreground text-xs">
                        {formatPrice(product.promoPrice ?? product.price)}
                      </p>
                    </div>
                    {product.status === 'Inactive' ? (
                      <StatusPill tone="neutral">Inactif</StatusPill>
                    ) : null}
                    <Button
                      type="button"
                      size="sm"
                      variant={picked ? 'secondary' : 'outline'}
                      disabled={picked || !canPickMore}
                      aria-label={
                        picked
                          ? `${product.name} déjà choisi`
                          : `Choisir ${product.name}`
                      }
                      onClick={() => {
                        onPick(product)
                        if (!keepOpen) {
                          setSearch('')
                          onOpenChange(false)
                        }
                      }}
                    >
                      {picked ? (
                        <Check className="size-4" aria-hidden />
                      ) : (
                        <Plus className="size-4" aria-hidden />
                      )}
                      {picked ? 'Choisi' : 'Choisir'}
                    </Button>
                  </li>
                )
              })}
            </ul>
          )}
        </div>
      </DialogContent>
    </Dialog>
  )
}

export function Thumbnail({
  url,
  className = 'size-10',
}: {
  url: string | null
  className?: string
}) {
  return url ? (
    <img
      src={mediaUrl(url)}
      alt=""
      className={`${className} shrink-0 rounded-lg border object-cover`}
    />
  ) : (
    <span
      aria-hidden
      className={`${className} bg-muted text-muted-foreground flex shrink-0 items-center justify-center rounded-lg border`}
    >
      <ImageOff className="size-4" />
    </span>
  )
}

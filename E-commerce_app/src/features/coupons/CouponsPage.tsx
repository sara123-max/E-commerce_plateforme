import { useState } from 'react'
import { useSearchParams } from 'react-router'
import {
  Loader2,
  Pencil,
  Plus,
  Search,
  TicketPercent,
  Trash2,
} from 'lucide-react'
import { toast } from 'sonner'
import { Button } from '@/components/ui/button'
import { ConfirmDialog } from '@/components/shared/ConfirmDialog'
import { FormAlert } from '@/components/shared/FormAlert'
import { PageHeader } from '@/components/shared/PageHeader'
import { Pagination } from '@/components/shared/Pagination'
import { StatusPill } from '@/components/shared/StatusPill'
import { useDebouncedValue } from '@/hooks/use-debounced-value'
import { cn } from '@/lib/utils'
import {
  couponStateLabels,
  couponStateTones,
  formatCouponValue,
  formatUses,
  formatValidity,
} from './coupon-labels'
import { CouponFormDialog } from './CouponFormDialog'
import { useCouponMutations, useCoupons, type Coupon } from './coupons-api'

const PAGE_SIZE = 20

/** The shop's promo codes (US-038/039, D35): list, search, create, change, delete if never used. */
export function CouponsPage() {
  const [params, setParams] = useSearchParams()
  const searchText = params.get('q') ?? ''
  const pageParam = Number(params.get('page'))
  const page = Number.isInteger(pageParam) && pageParam > 1 ? pageParam : 1
  const search = useDebouncedValue(searchText.trim())
  const coupons = useCoupons({
    page,
    pageSize: PAGE_SIZE,
    search: search || undefined,
  })
  const { remove } = useCouponMutations()
  // undefined: closed; null: new coupon; a coupon: editing it.
  const [editing, setEditing] = useState<Coupon | null | undefined>()
  const [deleting, setDeleting] = useState<Coupon | null>(null)
  const data = coupons.data

  function setParam(key: 'q' | 'page', value: string | undefined) {
    setParams(
      (current) => {
        const next = new URLSearchParams(current)
        if (value) next.set(key, value)
        else next.delete(key)
        if (key !== 'page') next.delete('page')
        return next
      },
      { replace: key === 'q' }
    )
  }

  async function confirmDelete() {
    if (!deleting) return
    try {
      await remove.mutateAsync(deleting.id)
      toast.success(`Coupon ${deleting.code} supprimé.`)
    } catch (caught) {
      toast.error(
        caught instanceof Error ? caught.message : 'Suppression impossible.'
      )
    } finally {
      setDeleting(null)
    }
  }

  return (
    <section>
      <PageHeader
        title="Coupons"
        description="Les codes promo que vos clients saisissent en commandant."
        actions={
          <Button size="lg" onClick={() => setEditing(null)}>
            <Plus aria-hidden />
            Nouveau coupon
          </Button>
        }
      />

      <div className="rounded-2xl bg-white p-4 shadow-sm md:p-6">
        <div role="search" className="mb-4 flex flex-wrap items-center gap-2">
          <div className="relative min-w-52 flex-1 sm:max-w-sm">
            <Search
              className="text-muted-foreground pointer-events-none absolute top-1/2 left-3 size-4 -translate-y-1/2"
              aria-hidden
            />
            <input
              type="search"
              aria-label="Rechercher un coupon"
              placeholder="Code"
              value={searchText}
              onChange={(event) => setParam('q', event.target.value)}
              className="bg-muted/60 focus-visible:ring-ring/50 h-9 w-full rounded-full border-0 pr-3 pl-9 text-sm outline-none focus-visible:ring-3"
            />
          </div>
        </div>

        {coupons.isPending ? (
          <p
            role="status"
            className="text-muted-foreground flex items-center justify-center gap-2 py-16 text-sm"
          >
            <Loader2 className="size-4 animate-spin" aria-hidden />
            Chargement des coupons…
          </p>
        ) : coupons.isError ? (
          <FormAlert>{coupons.error.message}</FormAlert>
        ) : data && data.items.length === 0 ? (
          <div className="flex flex-col items-center gap-3 py-16 text-center">
            <span className="bg-muted text-muted-foreground flex size-14 items-center justify-center rounded-2xl">
              <TicketPercent className="size-7" aria-hidden />
            </span>
            <p className="font-semibold">
              {search
                ? 'Aucun coupon ne correspond à cette recherche.'
                : 'Aucun coupon pour le moment.'}
            </p>
            {!search ? (
              <p className="text-muted-foreground max-w-sm text-sm">
                Créez un code (par exemple BIENVENUE10) pour offrir une
                réduction à vos clients.
              </p>
            ) : null}
          </div>
        ) : data ? (
          <>
            <div
              className={cn(
                'overflow-x-auto',
                coupons.isPlaceholderData && 'opacity-60'
              )}
            >
              <table className="w-full text-sm">
                <thead>
                  <tr className="text-muted-foreground border-b text-left">
                    <th scope="col" className="pr-3 pb-3 font-medium">
                      Code
                    </th>
                    <th scope="col" className="pr-3 pb-3 font-medium">
                      Réduction
                    </th>
                    <th
                      scope="col"
                      className="hidden pr-3 pb-3 font-medium md:table-cell"
                    >
                      Validité
                    </th>
                    <th
                      scope="col"
                      className="hidden pr-3 pb-3 text-center font-medium sm:table-cell"
                    >
                      Utilisations
                    </th>
                    <th
                      scope="col"
                      className="pr-3 pb-3 text-center font-medium"
                    >
                      État
                    </th>
                    <th scope="col" className="pb-3">
                      <span className="sr-only">Actions</span>
                    </th>
                  </tr>
                </thead>
                <tbody>
                  {data.items.map((coupon) => (
                    <tr key={coupon.id} className="border-b last:border-b-0">
                      <td className="py-3 pr-3 font-mono font-semibold tracking-wide">
                        {coupon.code}
                      </td>
                      <td className="py-3 pr-3 font-semibold whitespace-nowrap tabular-nums">
                        {formatCouponValue(coupon)}
                      </td>
                      <td className="text-muted-foreground hidden py-3 pr-3 md:table-cell">
                        {formatValidity(coupon)}
                      </td>
                      <td className="hidden py-3 pr-3 text-center tabular-nums sm:table-cell">
                        {formatUses(coupon)}
                      </td>
                      <td className="py-3 pr-3 text-center">
                        <StatusPill tone={couponStateTones[coupon.state]}>
                          {couponStateLabels[coupon.state]}
                        </StatusPill>
                      </td>
                      <td className="py-3">
                        <div className="flex justify-end gap-1">
                          <Button
                            variant="ghost"
                            size="icon"
                            aria-label={`Modifier ${coupon.code}`}
                            onClick={() => setEditing(coupon)}
                          >
                            <Pencil aria-hidden />
                          </Button>
                          <Button
                            variant="ghost"
                            size="icon"
                            className="text-destructive hover:text-destructive"
                            aria-label={`Supprimer ${coupon.code}`}
                            title={
                              coupon.usedCount > 0
                                ? 'Déjà utilisé : désactivez-le plutôt.'
                                : undefined
                            }
                            disabled={coupon.usedCount > 0}
                            onClick={() => setDeleting(coupon)}
                          >
                            <Trash2 aria-hidden />
                          </Button>
                        </div>
                      </td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
            <Pagination
              page={data.page}
              pageSize={data.pageSize}
              total={data.total}
              totalPages={data.totalPages}
              itemLabel="coupons"
              onPageChange={(next) =>
                setParam('page', next > 1 ? String(next) : undefined)
              }
            />
          </>
        ) : null}
      </div>

      {editing !== undefined ? (
        <CouponFormDialog
          key={editing?.id ?? 'new'}
          coupon={editing}
          open
          onOpenChange={(open) => {
            if (!open) setEditing(undefined)
          }}
        />
      ) : null}
      <ConfirmDialog
        open={deleting !== null}
        onOpenChange={(open) => {
          if (!open) setDeleting(null)
        }}
        title="Supprimer ce coupon ?"
        description={
          <>
            Le code <strong>{deleting?.code}</strong> ne pourra plus être
            utilisé. Cette action est définitive.
          </>
        }
        confirmLabel="Supprimer"
        destructive
        pending={remove.isPending}
        onConfirm={() => void confirmDelete()}
      />
    </section>
  )
}

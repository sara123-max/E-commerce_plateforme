import { useState } from 'react'
import { Link } from 'react-router'
import {
  AlertTriangle,
  Eye,
  EyeOff,
  Loader2,
  Pencil,
  Plus,
  Trash2,
  Truck,
} from 'lucide-react'
import { toast } from 'sonner'
import { Button } from '@/components/ui/button'
import { FormAlert } from '@/components/shared/FormAlert'
import { PageHeader } from '@/components/shared/PageHeader'
import { ConfirmDialog } from '@/components/shared/ConfirmDialog'
import { StatusPill } from '@/components/shared/StatusPill'
import { formatPrice } from '@/lib/money'
import {
  MAX_DELIVERY_METHODS,
  toDeliveryMethodInput,
  useDeliveryMethodMutations,
  useDeliveryMethods,
  type DeliveryMethod,
} from './delivery-api'
import { deliveryTypeLabels } from './delivery-form'
import { describeZones } from '@/lib/governorates'

/**
 * Delivery methods of the shop (US-073, D23): type, carrier, fee, free delivery threshold, zones, delay,
 * shown or hidden. Creating and editing happen on their own page (DeliveryMethodFormPage).
 * The menu entry needs delivery.manage; the API checks it again on every request.
 */
export function DeliveryMethodsPage() {
  const methods = useDeliveryMethods()
  const { update, remove } = useDeliveryMethodMutations()
  const [toDelete, setToDelete] = useState<DeliveryMethod | null>(null)
  const [toggling, setToggling] = useState<number | null>(null)

  const list = methods.data ?? []
  const activeCount = list.filter((method) => method.isActive).length
  const full = list.length >= MAX_DELIVERY_METHODS

  async function toggleActive(method: DeliveryMethod) {
    setToggling(method.id)
    try {
      await update.mutateAsync({
        id: method.id,
        input: { ...toDeliveryMethodInput(method), isActive: !method.isActive },
      })
      toast.success(
        method.isActive
          ? `« ${method.name} » n'est plus proposé aux clients.`
          : `« ${method.name} » est proposé aux clients.`
      )
    } catch (error) {
      toast.error(
        error instanceof Error ? error.message : 'Modification impossible.'
      )
    } finally {
      setToggling(null)
    }
  }

  async function confirmDelete() {
    if (!toDelete) return
    try {
      await remove.mutateAsync(toDelete.id)
      toast.success('Mode de livraison supprimé.')
    } catch (error) {
      toast.error(
        error instanceof Error ? error.message : 'Suppression impossible.'
      )
    } finally {
      setToDelete(null)
    }
  }

  return (
    <section>
      <PageHeader
        title="Livraison"
        description={
          methods.data
            ? list.length === 0
              ? 'Les modes de livraison que vos clients choisissent en commandant.'
              : `${list.length} mode${list.length > 1 ? 's' : ''} de livraison · ${activeCount} proposé${activeCount > 1 ? 's' : ''} aux clients`
            : undefined
        }
        actions={
          methods.data ? (
            full ? (
              <Button
                size="lg"
                className="px-4"
                disabled
                title={`${MAX_DELIVERY_METHODS} modes de livraison au maximum`}
              >
                <Plus aria-hidden />
                Nouveau mode
              </Button>
            ) : (
              <Button asChild size="lg" className="px-4">
                <Link to="/dashboard/delivery/new">
                  <Plus aria-hidden />
                  Nouveau mode
                </Link>
              </Button>
            )
          ) : null
        }
      />

      {methods.data && activeCount === 0 ? (
        <div
          role="alert"
          className="mb-4 flex items-start gap-3 rounded-2xl border border-amber-300 bg-amber-50 p-4 text-sm text-amber-900"
        >
          <AlertTriangle className="mt-0.5 size-5 shrink-0" aria-hidden />
          <p>
            <span className="font-semibold">
              Vos clients ne peuvent pas encore commander.
            </span>{' '}
            Proposez au moins un mode de livraison pour activer la commande dans
            votre boutique.
          </p>
        </div>
      ) : null}

      <div className="rounded-2xl bg-white p-4 shadow-sm md:p-6">
        {methods.isPending ? (
          <p
            role="status"
            className="text-muted-foreground flex items-center justify-center gap-2 py-12 text-sm"
          >
            <Loader2 className="size-4 animate-spin" aria-hidden />
            Chargement des modes de livraison…
          </p>
        ) : methods.isError ? (
          <div className="space-y-3">
            <FormAlert>{methods.error.message}</FormAlert>
            <Button variant="outline" onClick={() => methods.refetch()}>
              Réessayer
            </Button>
          </div>
        ) : list.length === 0 ? (
          <div className="flex flex-col items-center gap-3 py-12 text-center">
            <span className="bg-primary/10 text-primary flex size-14 items-center justify-center rounded-2xl">
              <Truck className="size-7" aria-hidden />
            </span>
            <p className="font-semibold">Aucun mode de livraison</p>
            <p className="text-muted-foreground max-w-sm text-sm">
              Créez par exemple « Livraison standard » à 7 DT en 2 à 4 jours, ou
              « Retrait en boutique » gratuit.
            </p>
            <Button asChild className="mt-2 px-4">
              <Link to="/dashboard/delivery/new">
                <Plus aria-hidden />
                Créer un mode de livraison
              </Link>
            </Button>
          </div>
        ) : (
          <div className="overflow-x-auto">
            <table className="w-full text-sm">
              <thead>
                <tr className="text-muted-foreground border-b text-left">
                  <th scope="col" className="pb-3 font-medium">
                    Mode
                  </th>
                  <th
                    scope="col"
                    className="hidden pb-3 text-right font-medium sm:table-cell"
                  >
                    Frais
                  </th>
                  <th
                    scope="col"
                    className="hidden pb-3 pl-6 font-medium md:table-cell"
                  >
                    Zones
                  </th>
                  <th
                    scope="col"
                    className="hidden pb-3 pl-6 font-medium lg:table-cell"
                  >
                    Délai
                  </th>
                  <th
                    scope="col"
                    className="hidden pb-3 pl-6 font-medium sm:table-cell"
                  >
                    Statut
                  </th>
                  <th scope="col" className="pb-3 text-right font-medium">
                    <span className="sr-only">Actions</span>
                  </th>
                </tr>
              </thead>
              <tbody>
                {list.map((method) => (
                  <tr key={method.id} className="border-b last:border-b-0">
                    <td className="max-w-xs py-3 pr-4">
                      <p className="truncate font-semibold">{method.name}</p>
                      <p className="text-muted-foreground truncate text-xs">
                        {deliveryTypeLabels[method.type]} · {method.carrier}
                      </p>
                      {/* Phone: fee, delay and status under the name (their columns are hidden). */}
                      <div className="mt-1.5 flex flex-wrap items-center gap-x-2 gap-y-1 text-xs sm:hidden">
                        <span className="tabular-nums">
                          <FeeLabel fee={method.fee} />
                        </span>
                        {method.estimatedDelay ? (
                          <span className="text-muted-foreground">
                            · {method.estimatedDelay}
                          </span>
                        ) : null}
                        <StatusLabel active={method.isActive} />
                      </div>
                    </td>
                    <td className="hidden py-3 text-right whitespace-nowrap tabular-nums sm:table-cell">
                      <FeeLabel fee={method.fee} />
                      {method.fee > 0 &&
                      method.freeShippingThreshold !== null ? (
                        <span className="text-muted-foreground block text-xs">
                          Gratuite dès{' '}
                          {formatPrice(method.freeShippingThreshold)}
                        </span>
                      ) : null}
                    </td>
                    <td className="text-muted-foreground hidden max-w-48 truncate py-3 pl-6 md:table-cell">
                      {describeZones(method.governorates)}
                    </td>
                    <td className="text-muted-foreground hidden py-3 pl-6 whitespace-nowrap lg:table-cell">
                      {method.estimatedDelay ?? '—'}
                    </td>
                    <td className="hidden py-3 pl-6 sm:table-cell">
                      <StatusLabel active={method.isActive} />
                    </td>
                    <td className="py-3 pl-2">
                      <div className="flex justify-end gap-1">
                        <Button
                          variant="ghost"
                          size="icon"
                          aria-label={
                            method.isActive
                              ? `Masquer ${method.name}`
                              : `Proposer ${method.name}`
                          }
                          title={
                            method.isActive
                              ? 'Masquer aux clients'
                              : 'Proposer aux clients'
                          }
                          disabled={toggling === method.id}
                          onClick={() => toggleActive(method)}
                        >
                          {toggling === method.id ? (
                            <Loader2 className="animate-spin" aria-hidden />
                          ) : method.isActive ? (
                            <EyeOff aria-hidden />
                          ) : (
                            <Eye aria-hidden />
                          )}
                        </Button>
                        <Button
                          asChild
                          variant="ghost"
                          size="icon"
                          title="Modifier"
                        >
                          <Link
                            to={`/dashboard/delivery/${method.id}`}
                            aria-label={`Modifier ${method.name}`}
                          >
                            <Pencil aria-hidden />
                          </Link>
                        </Button>
                        <Button
                          variant="ghost"
                          size="icon"
                          className="hover:text-destructive"
                          aria-label={`Supprimer ${method.name}`}
                          title="Supprimer"
                          onClick={() => setToDelete(method)}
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
        )}
      </div>

      <ConfirmDialog
        open={toDelete !== null}
        onOpenChange={(open) => !open && setToDelete(null)}
        title="Supprimer le mode de livraison ?"
        description={
          toDelete
            ? `« ${toDelete.name} » ne sera plus proposé. Les commandes déjà passées gardent leurs frais de livraison.`
            : ''
        }
        confirmLabel="Supprimer"
        destructive
        pending={remove.isPending}
        onConfirm={confirmDelete}
      />
    </section>
  )
}

function FeeLabel({ fee }: { fee: number }) {
  return fee === 0 ? (
    <span className="font-medium text-[#00866F]">Gratuite</span>
  ) : (
    <>{formatPrice(fee)}</>
  )
}

function StatusLabel({ active }: { active: boolean }) {
  return active ? (
    <StatusPill tone="success">Proposé</StatusPill>
  ) : (
    <StatusPill tone="neutral">Masqué</StatusPill>
  )
}

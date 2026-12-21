import { useState } from 'react'
import { Link, useNavigate, useParams } from 'react-router'
import { ArrowLeft, Ban, Loader2, LogIn, RotateCcw } from 'lucide-react'
import { toast } from 'sonner'
import { Button } from '@/components/ui/button'
import {
  Dialog,
  DialogContent,
  DialogDescription,
  DialogFooter,
  DialogHeader,
  DialogTitle,
} from '@/components/ui/dialog'
import { ConfirmDialog } from '@/components/shared/ConfirmDialog'
import { FormAlert } from '@/components/shared/FormAlert'
import { StatusPill } from '@/components/shared/StatusPill'
import { TextAreaField } from '@/components/shared/TextAreaField'
import { useSession } from '@/features/auth/session/use-session'
import { startSession } from '@/features/auth/session/session'
import { formatDate, formatDateTime } from '@/features/orders/order-labels'
import {
  billingPeriodLabels,
  periodEnd,
  subscriptionName,
  subscriptionStatus,
} from '@/features/subscription/subscription-labels'
import type { Subscription } from '@/features/subscription/subscription-api'
import { formatPrice } from '@/lib/money'
import {
  useAdminMutations,
  useAdminStore,
  type AdminStoreDetails,
} from '../admin-api'
import { AdminCard, AdminLoading } from '../admin-ui'
import {
  storeStatusLabels,
  storeStatusTones,
  subscriptionStateLabels,
  subscriptionStateTones,
} from '../admin-labels'
import {
  ConfirmPaymentDialog,
  type PaymentToConfirm,
} from '../ConfirmPaymentDialog'

/** One shop (US-059…061): owner, subscription, usage, history; suspend / reactivate; support access. */
export function AdminStoreDetailPage() {
  const { storeId } = useParams()
  const id = Number(storeId)
  const store = useAdminStore(id)

  return (
    <section className="space-y-6">
      <Link
        to="/admin"
        className="text-muted-foreground hover:text-foreground inline-flex items-center gap-1 text-sm"
      >
        <ArrowLeft className="size-4" aria-hidden />
        Toutes les boutiques
      </Link>
      {store.isPending ? (
        <AdminLoading>Chargement de la boutique…</AdminLoading>
      ) : store.isError ? (
        <FormAlert>{store.error.message}</FormAlert>
      ) : (
        <StoreDetails store={store.data} />
      )}
    </section>
  )
}

function StoreDetails({ store }: { store: AdminStoreDetails }) {
  const session = useSession()
  const navigate = useNavigate()
  const { reactivate, access } = useAdminMutations()
  const [suspending, setSuspending] = useState(false)
  const [reactivating, setReactivating] = useState(false)
  const [paying, setPaying] = useState<PaymentToConfirm | null>(null)

  async function enterShop() {
    if (session.status !== 'authenticated') return
    try {
      const granted = await access.mutateAsync(store.id)
      startSession({
        accessToken: granted.accessToken,
        accessTokenExpiresAt: granted.accessTokenExpiresAt,
        user: session.session.user,
        store: granted.store,
      })
      navigate('/dashboard')
    } catch (caught) {
      toast.error(
        caught instanceof Error ? caught.message : 'Accès impossible.'
      )
    }
  }

  async function confirmReactivate() {
    try {
      await reactivate.mutateAsync(store.id)
      toast.success(`${store.name} est réactivée.`)
    } catch (caught) {
      toast.error(
        caught instanceof Error ? caught.message : 'Réactivation impossible.'
      )
    } finally {
      setReactivating(false)
    }
  }

  const { usage } = store
  return (
    <>
      <div className="flex flex-wrap items-start justify-between gap-4">
        <div className="space-y-1">
          <div className="flex flex-wrap items-center gap-2">
            <h1 className="text-2xl font-bold tracking-tight">{store.name}</h1>
            <StatusPill tone={storeStatusTones[store.status]}>
              {storeStatusLabels[store.status]}
            </StatusPill>
            <StatusPill tone={subscriptionStateTones[store.subscriptionState]}>
              {subscriptionStateLabels[store.subscriptionState]}
            </StatusPill>
          </div>
          <p className="text-muted-foreground text-sm">
            {store.subdomain}.tunishop.com · créée le{' '}
            {formatDate(store.created)}
          </p>
        </div>
        <div className="flex flex-wrap gap-2">
          <Button
            variant="outline"
            size="lg"
            onClick={enterShop}
            disabled={access.isPending}
          >
            {access.isPending ? (
              <Loader2 className="animate-spin" aria-hidden />
            ) : (
              <LogIn aria-hidden />
            )}
            Entrer dans la boutique
          </Button>
          {store.status === 'Suspended' ? (
            <Button size="lg" onClick={() => setReactivating(true)}>
              <RotateCcw aria-hidden />
              Réactiver
            </Button>
          ) : (
            <Button
              size="lg"
              className="bg-destructive hover:bg-destructive/90 text-white"
              onClick={() => setSuspending(true)}
            >
              <Ban aria-hidden />
              Suspendre
            </Button>
          )}
        </div>
      </div>

      {store.suspension ? (
        <div
          role="status"
          className="rounded-2xl bg-[#FDECEA] p-4 text-sm text-[#8A1C12]"
        >
          <p className="font-semibold">
            Suspendue le {formatDateTime(store.suspension.suspendedAt)}
            {store.suspension.suspendedBy
              ? ` par ${store.suspension.suspendedBy}`
              : ''}
          </p>
          <p className="mt-1">Motif : {store.suspension.reason}</p>
        </div>
      ) : null}

      <div className="grid gap-6 lg:grid-cols-3">
        <AdminCard>
          <h2 className="mb-3 font-semibold">Propriétaire</h2>
          {store.owner ? (
            <dl className="space-y-1 text-sm">
              <dt className="sr-only">Nom</dt>
              <dd className="font-medium">{store.owner.fullName}</dd>
              <dt className="sr-only">Contact</dt>
              <dd className="text-muted-foreground">
                {store.owner.email ?? store.owner.phone ?? '—'}
              </dd>
            </dl>
          ) : (
            <p className="text-muted-foreground text-sm">Inconnu</p>
          )}
          <h3 className="mt-4 mb-1 text-sm font-semibold">
            Contact de la boutique
          </h3>
          <p className="text-muted-foreground text-sm">
            {[store.contactEmail, store.contactPhone]
              .filter(Boolean)
              .join(' · ') || '—'}
          </p>
        </AdminCard>

        <AdminCard className="lg:col-span-2">
          <h2 className="mb-3 font-semibold">Utilisation</h2>
          <dl className="grid grid-cols-2 gap-3 text-sm sm:grid-cols-4">
            <Figure
              label="Produits"
              value={`${usage.products}${usage.maxProducts !== null ? ` / ${usage.maxProducts}` : ''}`}
            />
            <Figure
              label="Utilisateurs"
              value={`${usage.users}${usage.maxUsers !== null ? ` / ${usage.maxUsers}` : ''}`}
            />
            <Figure label="Commandes" value={String(usage.orders)} />
            <Figure label="Clients" value={String(usage.customers)} />
          </dl>
        </AdminCard>
      </div>

      <AdminCard>
        <h2 className="mb-4 font-semibold">Abonnement</h2>
        <div className="grid gap-4 md:grid-cols-3">
          <SubscriptionBox
            title="En cours"
            subscription={store.current}
            empty="Rien en cours : boutique en lecture seule."
          />
          <SubscriptionBox
            title="Période suivante (payée)"
            subscription={store.next}
            empty="Aucune."
          />
          <div className="rounded-xl bg-[#F5F6FA] p-4 text-sm">
            <p className="text-muted-foreground mb-1">Demande en attente</p>
            {store.pending ? (
              <>
                <p className="font-semibold">
                  {store.pending.planName}
                  {store.pending.billingPeriod
                    ? ` · ${billingPeriodLabels[store.pending.billingPeriod]}`
                    : ''}
                </p>
                <p>
                  {store.pending.price !== null
                    ? formatPrice(store.pending.price)
                    : ''}
                </p>
                <Button
                  className="mt-3"
                  onClick={() =>
                    setPaying({
                      id: store.pending!.id,
                      storeName: store.name,
                      planName: store.pending!.planName,
                      billingPeriod: store.pending!.billingPeriod,
                      price: store.pending!.price,
                    })
                  }
                >
                  Confirmer le paiement
                </Button>
              </>
            ) : (
              <p>Aucune.</p>
            )}
          </div>
        </div>

        <h3 className="mt-6 mb-2 text-sm font-semibold">Historique</h3>
        <div className="overflow-x-auto">
          <table className="w-full text-sm">
            <caption className="sr-only">Historique de l'abonnement</caption>
            <thead className="text-muted-foreground text-left">
              <tr className="border-b">
                <th scope="col" className="py-2 pr-4 font-medium">
                  Formule
                </th>
                <th scope="col" className="py-2 pr-4 font-medium">
                  Statut
                </th>
                <th scope="col" className="py-2 pr-4 font-medium">
                  Période
                </th>
                <th scope="col" className="py-2 text-right font-medium">
                  Payé
                </th>
              </tr>
            </thead>
            <tbody>
              {store.history.map((row) => {
                const status = subscriptionStatus(row)
                const end = periodEnd(row)
                return (
                  <tr key={row.id} className="border-b last:border-0">
                    <td className="py-2 pr-4">{subscriptionName(row)}</td>
                    <td className="py-2 pr-4">
                      <StatusPill tone={status.tone}>{status.label}</StatusPill>
                    </td>
                    <td className="text-muted-foreground py-2 pr-4">
                      {row.startsAt && end
                        ? `${formatDate(row.startsAt)} – ${formatDate(end)}`
                        : '—'}
                    </td>
                    <td className="py-2 text-right tabular-nums">
                      {row.amountPaid !== null
                        ? formatPrice(row.amountPaid)
                        : '—'}
                    </td>
                  </tr>
                )
              })}
            </tbody>
          </table>
        </div>
      </AdminCard>

      <SuspendDialog
        open={suspending}
        store={store}
        onClose={() => setSuspending(false)}
      />
      <ConfirmDialog
        open={reactivating}
        onOpenChange={setReactivating}
        title={`Réactiver ${store.name} ?`}
        description="L'équipe retrouve l'accès au tableau de bord. La boutique rouvre au public si son essai ou sa période payée est en cours."
        confirmLabel="Réactiver"
        pending={reactivate.isPending}
        onConfirm={confirmReactivate}
      />
      <ConfirmPaymentDialog payment={paying} onClose={() => setPaying(null)} />
    </>
  )
}

function Figure({ label, value }: { label: string; value: string }) {
  return (
    <div className="rounded-xl bg-[#F5F6FA] p-3">
      <dt className="text-muted-foreground">{label}</dt>
      <dd className="mt-1 text-lg font-semibold tabular-nums">{value}</dd>
    </div>
  )
}

function SubscriptionBox({
  title,
  subscription,
  empty,
}: {
  title: string
  subscription: Subscription | null
  empty: string
}) {
  const end = subscription ? periodEnd(subscription) : null
  return (
    <div className="rounded-xl bg-[#F5F6FA] p-4 text-sm">
      <p className="text-muted-foreground mb-1">{title}</p>
      {subscription ? (
        <>
          <p className="font-semibold">
            {subscriptionName(subscription)}
            {subscription.billingPeriod
              ? ` · ${billingPeriodLabels[subscription.billingPeriod]}`
              : ''}
          </p>
          {end ? <p>Jusqu'au {formatDate(end)}</p> : null}
          {subscription.cancellationRequestedAt ? (
            <p className="text-amber-700">Résiliation demandée</p>
          ) : null}
        </>
      ) : (
        <p>{empty}</p>
      )}
    </div>
  )
}

function SuspendDialog({
  open,
  store,
  onClose,
}: {
  open: boolean
  store: AdminStoreDetails
  onClose: () => void
}) {
  const { suspend } = useAdminMutations()
  const [reason, setReason] = useState('')
  const [error, setError] = useState<string>()

  async function submit(event: React.FormEvent) {
    event.preventDefault()
    const text = reason.trim()
    if (!text) return setError('Indiquez le motif de la suspension.')
    if (text.length > 500) return setError('500 caractères au maximum.')
    try {
      await suspend.mutateAsync({ id: store.id, reason: text })
      toast.success(`${store.name} est suspendue.`)
      setReason('')
      onClose()
    } catch (caught) {
      setError(
        caught instanceof Error ? caught.message : 'Suspension impossible.'
      )
    }
  }

  return (
    <Dialog open={open} onOpenChange={(next) => !next && onClose()}>
      <DialogContent className="sm:max-w-md">
        <form onSubmit={submit} className="space-y-4" noValidate>
          <DialogHeader>
            <DialogTitle>Suspendre {store.name} ?</DialogTitle>
            <DialogDescription>
              La boutique est fermée au public et son équipe ne peut plus rien
              faire. Aucune donnée n'est supprimée ; vous pourrez la réactiver.
            </DialogDescription>
          </DialogHeader>
          <TextAreaField
            label="Motif"
            hint="Gardé avec la suspension et dans le journal d'audit. L'équipe voit seulement que la boutique est suspendue."
            value={reason}
            onChange={(event) => {
              setReason(event.target.value)
              setError(undefined)
            }}
            error={error}
            rows={3}
          />
          <DialogFooter>
            <Button type="button" variant="outline" size="lg" onClick={onClose}>
              Annuler
            </Button>
            <Button
              type="submit"
              size="lg"
              className="bg-destructive hover:bg-destructive/90 text-white"
              disabled={suspend.isPending}
            >
              {suspend.isPending ? (
                <Loader2 className="animate-spin" aria-hidden />
              ) : null}
              Suspendre
            </Button>
          </DialogFooter>
        </form>
      </DialogContent>
    </Dialog>
  )
}

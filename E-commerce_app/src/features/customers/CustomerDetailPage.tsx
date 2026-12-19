import { useState, type FormEvent, type ReactNode } from 'react'
import { Link, useParams } from 'react-router'
import {
  ArrowLeft,
  Ban,
  Loader2,
  MapPin,
  Pencil,
  StickyNote,
  Unlock,
} from 'lucide-react'
import { toast } from 'sonner'
import { Button } from '@/components/ui/button'
import { ConfirmDialog } from '@/components/shared/ConfirmDialog'
import { FormAlert } from '@/components/shared/FormAlert'
import { Pagination } from '@/components/shared/Pagination'
import { StatusPill } from '@/components/shared/StatusPill'
import { useCan } from '@/features/auth/session/use-can'
import { ApiError } from '@/lib/api-client'
import { formatPrice } from '@/lib/money'
import { Permissions } from '@/lib/permissions'
import { cn } from '@/lib/utils'
import { formatDate, formatDateTime } from '../orders/order-labels'
import {
  useAddCustomerNote,
  useCustomer,
  useCustomerActions,
  useCustomerNotes,
  useCustomerOrders,
  type CustomerDetails,
} from './customers-api'
import { BlockCustomerDialog, RenameCustomerDialog } from './CustomerDialogs'
import { OrderStatusPill } from '../orders/OrderStatusPill'

/** A customer's file (US-025, D33): contact, statistics, addresses, orders, internal notes, block / rename. */
export function CustomerDetailPage() {
  const id = Number(useParams().customerId)
  const customer = useCustomer(id)

  const back = (
    <Link
      to="/dashboard/customers"
      className="text-muted-foreground hover:text-foreground mb-4 inline-flex items-center gap-1.5 text-sm"
    >
      <ArrowLeft className="size-4" aria-hidden />
      Clients
    </Link>
  )

  if (!Number.isInteger(id) || id <= 0 || customer.isError) {
    const notFound =
      !customer.isError ||
      (customer.error instanceof ApiError && customer.error.status === 404)
    return (
      <section>
        {back}
        <FormAlert>
          {notFound
            ? "Ce client n'existe pas dans votre boutique."
            : customer.error.message}
        </FormAlert>
      </section>
    )
  }

  if (customer.isPending) {
    return (
      <p
        role="status"
        className="text-muted-foreground flex items-center gap-2 py-16 text-sm"
      >
        <Loader2 className="size-4 animate-spin" aria-hidden />
        Chargement du client…
      </p>
    )
  }

  return (
    <section aria-labelledby="customer-title">
      {back}
      <CustomerView customer={customer.data} />
    </section>
  )
}

function CustomerView({ customer }: { customer: CustomerDetails }) {
  const canManage = useCan(Permissions.CustomersManage)
  const { unblock } = useCustomerActions(customer.id)
  const [renaming, setRenaming] = useState(false)
  const [blocking, setBlocking] = useState(false)
  const [unblocking, setUnblocking] = useState(false)

  async function confirmUnblock() {
    try {
      await unblock.mutateAsync()
      toast.success(`${customer.fullName} est débloqué.`)
    } catch (error) {
      toast.error(
        error instanceof Error ? error.message : 'Déblocage impossible.'
      )
    } finally {
      setUnblocking(false)
    }
  }

  return (
    <>
      <div className="mb-6 flex flex-wrap items-start justify-between gap-4">
        <div className="space-y-2">
          <h1
            id="customer-title"
            className="text-2xl font-bold tracking-tight md:text-[1.75rem]"
          >
            {customer.fullName}
          </h1>
          <div className="text-muted-foreground flex flex-wrap items-center gap-2 text-sm">
            <StatusPill tone={customer.isBlocked ? 'danger' : 'success'}>
              {customer.isBlocked ? 'Bloqué' : 'Actif'}
            </StatusPill>
            <span>Client depuis le {formatDate(customer.registeredAt)}</span>
          </div>
        </div>
        {canManage ? (
          <div className="flex flex-wrap gap-2">
            <Button
              variant="outline"
              size="lg"
              onClick={() => setRenaming(true)}
            >
              <Pencil aria-hidden />
              Modifier le nom
            </Button>
            {customer.isBlocked ? (
              <Button
                variant="outline"
                size="lg"
                onClick={() => setUnblocking(true)}
              >
                <Unlock aria-hidden />
                Débloquer
              </Button>
            ) : (
              <Button
                variant="destructive"
                size="lg"
                onClick={() => setBlocking(true)}
              >
                <Ban aria-hidden />
                Bloquer
              </Button>
            )}
          </div>
        ) : null}
      </div>

      {customer.isBlocked && customer.blockedReason ? (
        <div
          role="status"
          className="mb-5 rounded-xl border border-[#EF3826]/30 bg-[#FCD7D4]/50 p-4 text-sm"
        >
          <span className="font-semibold">Raison du blocage :</span>{' '}
          {customer.blockedReason}
        </div>
      ) : null}

      <div className="mb-5 grid grid-cols-2 gap-4 lg:grid-cols-4">
        <Stat label="Commandes" value={String(customer.orderCount)} />
        <Stat label="Livrées" value={String(customer.deliveredOrderCount)} />
        <Stat
          label="Total dépensé"
          value={formatPrice(customer.totalSpent)}
          hint="Commandes livrées"
        />
        <Stat
          label="Dernière commande"
          value={customer.lastOrderAt ? formatDate(customer.lastOrderAt) : '—'}
        />
      </div>

      <div className="grid gap-5 lg:grid-cols-3">
        <div className="min-w-0 space-y-5 lg:col-span-2">
          <Card>
            <h2 className="mb-4 font-semibold">Commandes</h2>
            <CustomerOrders customerId={customer.id} />
          </Card>
        </div>

        <div className="min-w-0 space-y-5">
          <Card>
            <h2 className="mb-3 font-semibold">Contact</h2>
            <dl className="space-y-2 text-sm">
              <div>
                <dt className="text-muted-foreground text-xs">E-mail</dt>
                <dd className="break-all">{customer.email ?? '—'}</dd>
              </div>
              <div>
                <dt className="text-muted-foreground text-xs">Téléphone</dt>
                <dd>{customer.phone ?? '—'}</dd>
              </div>
            </dl>
          </Card>

          <Card>
            <h2 className="mb-3 flex items-center gap-2 font-semibold">
              <MapPin className="text-muted-foreground size-4" aria-hidden />
              Adresses
            </h2>
            {customer.addresses.length === 0 ? (
              <p className="text-muted-foreground text-sm">
                Aucune adresse enregistrée.
              </p>
            ) : (
              <ul className="space-y-3 text-sm">
                {customer.addresses.map((address) => (
                  <li key={address.id} className="rounded-xl bg-[#F5F6FA] p-3">
                    <p className="font-medium">
                      {address.label ?? address.fullName}
                      {address.isDefault ? (
                        <span className="text-muted-foreground font-normal">
                          {' '}
                          · par défaut
                        </span>
                      ) : null}
                    </p>
                    <p className="text-muted-foreground">
                      {address.street},{' '}
                      {address.postalCode ? `${address.postalCode} ` : ''}
                      {address.city} ({address.governorate})
                    </p>
                    <p className="text-muted-foreground">{address.phone}</p>
                  </li>
                ))}
              </ul>
            )}
          </Card>

          <Card>
            <h2 className="mb-3 flex items-center gap-2 font-semibold">
              <StickyNote
                className="text-muted-foreground size-4"
                aria-hidden
              />
              Notes internes
              {customer.noteCount ? ` (${customer.noteCount})` : ''}
            </h2>
            <CustomerNotes customerId={customer.id} canWrite={canManage} />
          </Card>
        </div>
      </div>

      <RenameCustomerDialog
        key={customer.fullName}
        customer={customer}
        open={renaming}
        onOpenChange={setRenaming}
      />
      <BlockCustomerDialog
        customer={customer}
        open={blocking}
        onOpenChange={setBlocking}
      />
      <ConfirmDialog
        open={unblocking}
        onOpenChange={setUnblocking}
        title={`Débloquer ${customer.fullName} ?`}
        description="Le client pourra de nouveau se connecter et commander."
        confirmLabel="Débloquer"
        onConfirm={confirmUnblock}
        pending={unblock.isPending}
      />
    </>
  )
}

function CustomerOrders({ customerId }: { customerId: number }) {
  const [page, setPage] = useState(1)
  const orders = useCustomerOrders(customerId, page)
  const data = orders.data

  if (orders.isPending) {
    return (
      <p
        role="status"
        className="text-muted-foreground flex items-center gap-2 text-sm"
      >
        <Loader2 className="size-4 animate-spin" aria-hidden />
        Chargement…
      </p>
    )
  }
  if (orders.isError) return <FormAlert>{orders.error.message}</FormAlert>
  if (!data || data.items.length === 0) {
    return (
      <p className="text-muted-foreground text-sm">
        Ce client n'a pas encore commandé.
      </p>
    )
  }

  return (
    <>
      <div
        className={cn(
          'overflow-x-auto',
          orders.isPlaceholderData && 'opacity-60'
        )}
      >
        <table className="w-full text-sm">
          <thead>
            <tr className="text-muted-foreground border-b text-left">
              <th scope="col" className="pr-3 pb-3 font-medium">
                Commande
              </th>
              <th
                scope="col"
                className="hidden pr-3 pb-3 font-medium sm:table-cell"
              >
                Date
              </th>
              <th
                scope="col"
                className="hidden pr-3 pb-3 text-center font-medium sm:table-cell"
              >
                Articles
              </th>
              <th scope="col" className="pb-3 text-right font-medium">
                Total
              </th>
              <th scope="col" className="pb-3 pl-3 font-medium">
                Statut
              </th>
            </tr>
          </thead>
          <tbody>
            {data.items.map((order) => (
              <tr key={order.number} className="border-b last:border-b-0">
                <td className="py-3 pr-3">
                  <Link
                    to={`/dashboard/orders/${order.number}`}
                    className="text-primary font-semibold hover:underline"
                  >
                    {order.reference}
                  </Link>
                </td>
                <td className="text-muted-foreground hidden py-3 pr-3 sm:table-cell">
                  {formatDate(order.placedAt)}
                </td>
                <td className="hidden py-3 text-center tabular-nums sm:table-cell">
                  {order.itemCount}
                </td>
                <td className="py-3 text-right font-semibold whitespace-nowrap tabular-nums">
                  {formatPrice(order.total)}
                </td>
                <td className="py-3 pl-3">
                  <OrderStatusPill status={order.status} />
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
        itemLabel="commandes"
        onPageChange={setPage}
      />
    </>
  )
}

const NOTE_MAX = 1000

/** Internal notes (D33): newest first, signed and dated, never shown to the customer. */
function CustomerNotes({
  customerId,
  canWrite,
}: {
  customerId: number
  canWrite: boolean
}) {
  const notes = useCustomerNotes(customerId)
  const add = useAddCustomerNote(customerId)
  const [text, setText] = useState('')
  const [error, setError] = useState<string | null>(null)

  async function submit(event: FormEvent) {
    event.preventDefault()
    const value = text.trim()
    if (!value) {
      setError('Écrivez une note.')
      return
    }
    setError(null)
    try {
      await add.mutateAsync(value)
      setText('')
    } catch (caught) {
      setError(
        caught instanceof Error ? caught.message : 'Enregistrement impossible.'
      )
    }
  }

  return (
    <div className="space-y-3">
      {canWrite ? (
        <form onSubmit={submit} noValidate className="space-y-2">
          <label htmlFor={`note-${customerId}`} className="sr-only">
            Nouvelle note
          </label>
          <textarea
            id={`note-${customerId}`}
            value={text}
            maxLength={NOTE_MAX}
            onChange={(event) => setText(event.target.value)}
            placeholder="Ex. : préfère être appelé le soir"
            aria-invalid={error ? true : undefined}
            className="border-input placeholder:text-muted-foreground focus-visible:border-ring focus-visible:ring-ring/50 min-h-16 w-full rounded-lg border bg-transparent px-2.5 py-2 text-sm outline-none focus-visible:ring-3"
          />
          {error ? (
            <p role="alert" className="text-destructive text-sm">
              {error}
            </p>
          ) : null}
          <div className="flex justify-end">
            <Button
              type="submit"
              size="sm"
              disabled={add.isPending}
              aria-busy={add.isPending || undefined}
            >
              {add.isPending ? (
                <Loader2 className="animate-spin" aria-hidden />
              ) : null}
              Ajouter la note
            </Button>
          </div>
        </form>
      ) : null}

      {notes.isPending ? (
        <p role="status" className="text-muted-foreground text-sm">
          Chargement…
        </p>
      ) : notes.isError ? (
        <FormAlert>{notes.error.message}</FormAlert>
      ) : notes.data.length === 0 ? (
        <p className="text-muted-foreground text-sm">
          Aucune note. Jamais visibles par le client.
        </p>
      ) : (
        <ul className="space-y-2">
          {notes.data.map((note) => (
            <li
              key={note.id}
              className={cn(
                'rounded-xl p-3 text-sm',
                note.isMine ? 'bg-primary/5' : 'bg-[#F5F6FA]'
              )}
            >
              <p className="text-muted-foreground mb-1 text-xs">
                <span className="text-foreground font-semibold">
                  {note.isMine ? 'Vous' : note.authorName}
                </span>
                {' · '}
                {formatDateTime(note.createdAt)}
              </p>
              <p className="whitespace-pre-line">{note.text}</p>
            </li>
          ))}
        </ul>
      )}
    </div>
  )
}

function Card({ children }: { children: ReactNode }) {
  return <div className="rounded-2xl bg-white p-5 shadow-sm">{children}</div>
}

function Stat({
  label,
  value,
  hint,
}: {
  label: string
  value: string
  hint?: string
}) {
  return (
    <div className="rounded-2xl bg-white p-4 shadow-sm">
      <p className="text-muted-foreground text-xs font-medium">{label}</p>
      <p className="mt-1 text-xl font-bold tabular-nums">{value}</p>
      {hint ? <p className="text-muted-foreground text-xs">{hint}</p> : null}
    </div>
  )
}

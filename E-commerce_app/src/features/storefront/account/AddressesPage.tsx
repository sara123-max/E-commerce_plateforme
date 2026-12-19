import { useState } from 'react'
import { useMutation, useQueryClient } from '@tanstack/react-query'
import { Loader2, MapPin, Pencil, Plus, Star, Trash2 } from 'lucide-react'
import { toast } from 'sonner'
import { Button } from '@/components/ui/button'
import { ConfirmDialog } from '@/components/shared/ConfirmDialog'
import { AddressForm } from '../customer/AddressForm'
import {
  addressesApi,
  addressesKey,
  formatAddress,
  useMyAddresses,
  type CustomerAddress,
} from '../customer/addresses-api'
import { useCustomerSession } from '../customer/customer-session'

/** Same limit as the server (CustomerAddress: 10 per customer). */
const MAX_ADDRESSES = 10

type Editing = { mode: 'new' } | { mode: 'edit'; id: number } | null

/** Mes adresses (US-076): several delivery addresses, one by default, used to pre-fill the checkout. */
export function AddressesPage() {
  const session = useCustomerSession()
  const addresses = useMyAddresses()
  const queryClient = useQueryClient()
  const [editing, setEditing] = useState<Editing>(null)
  const [toDelete, setToDelete] = useState<CustomerAddress | null>(null)

  const refresh = () =>
    queryClient.invalidateQueries({ queryKey: addressesKey() })

  const remove = useMutation({
    mutationFn: (id: number) => addressesApi.remove(id),
    onSuccess: async () => {
      await refresh()
      toast.success('Adresse supprimée.')
    },
    onError: (error) => toast.error(error.message),
    onSettled: () => setToDelete(null),
  })

  const makeDefault = useMutation({
    mutationFn: (a: CustomerAddress) =>
      addressesApi.update(a.id, {
        label: a.label,
        fullName: a.fullName,
        phone: a.phone,
        street: a.street,
        city: a.city,
        governorate: a.governorate,
        postalCode: a.postalCode,
        isDefault: true,
      }),
    onSuccess: async () => {
      await refresh()
      toast.success('Adresse par défaut modifiée.')
    },
    onError: (error) => toast.error(error.message),
  })

  const customer =
    session.status === 'authenticated' ? session.session.customer : null
  const list = addresses.data ?? []
  const full = list.length >= MAX_ADDRESSES

  return (
    <section aria-labelledby="addresses-title">
      <div className="mb-4 flex flex-wrap items-center justify-between gap-3">
        <h2 id="addresses-title" className="text-2xl font-bold">
          Mes adresses
        </h2>
        {addresses.data && editing?.mode !== 'new' ? (
          <Button
            type="button"
            className="h-10 rounded-full bg-black px-5 text-white hover:bg-black/80"
            disabled={full}
            title={full ? `${MAX_ADDRESSES} adresses au maximum` : undefined}
            onClick={() => setEditing({ mode: 'new' })}
          >
            <Plus aria-hidden />
            Ajouter une adresse
          </Button>
        ) : null}
      </div>

      {addresses.isPending ? (
        <p
          role="status"
          className="flex items-center gap-2 py-12 text-black/60"
        >
          <Loader2 className="size-5 animate-spin" aria-hidden />
          Chargement de vos adresses…
        </p>
      ) : addresses.isError ? (
        <p role="alert" className="py-6 text-black/60">
          {addresses.error.message}
        </p>
      ) : (
        <div className="space-y-4">
          {editing?.mode === 'new' ? (
            <div className="rounded-2xl border border-black p-5 md:p-6">
              <h3 className="mb-4 font-bold">Nouvelle adresse</h3>
              <AddressForm
                defaultFullName={customer?.fullName}
                defaultPhone={customer?.phone ?? ''}
                onSaved={() => {
                  setEditing(null)
                  toast.success('Adresse ajoutée.')
                }}
                onCancel={() => setEditing(null)}
              />
            </div>
          ) : null}

          {list.length === 0 && editing?.mode !== 'new' ? (
            <div className="flex flex-col items-center gap-3 rounded-2xl border border-black/10 px-6 py-14 text-center">
              <span className="flex size-16 items-center justify-center rounded-full bg-[#F0F0F0]">
                <MapPin className="size-7 text-black/50" aria-hidden />
              </span>
              <p className="text-lg font-bold">Aucune adresse enregistrée</p>
              <p className="max-w-sm text-sm text-black/60">
                Ajoutez une adresse : elle sera proposée automatiquement lors de
                vos prochaines commandes.
              </p>
            </div>
          ) : null}

          <ul className="grid gap-4 md:grid-cols-2" aria-label="Adresses">
            {list.map((a) =>
              editing?.mode === 'edit' && editing.id === a.id ? (
                <li
                  key={a.id}
                  className="rounded-2xl border border-black p-5 md:col-span-2 md:p-6"
                >
                  <h3 className="mb-4 font-bold">Modifier l’adresse</h3>
                  <AddressForm
                    address={a}
                    onSaved={() => {
                      setEditing(null)
                      toast.success('Adresse modifiée.')
                    }}
                    onCancel={() => setEditing(null)}
                  />
                </li>
              ) : (
                <li
                  key={a.id}
                  className="flex flex-col rounded-2xl border border-black/10 p-5"
                >
                  <div className="flex items-start justify-between gap-3">
                    <p className="font-bold">{a.label ?? a.fullName}</p>
                    {a.isDefault ? (
                      <span className="rounded-full bg-black px-3 py-1 text-xs font-semibold text-white">
                        Par défaut
                      </span>
                    ) : null}
                  </div>
                  <div className="mt-2 flex-1 text-sm text-black/60">
                    {a.label ? (
                      <p className="text-black">{a.fullName}</p>
                    ) : null}
                    <p>{formatAddress(a)}</p>
                    <p>{a.phone}</p>
                  </div>
                  <div className="mt-4 flex flex-wrap gap-2 border-t border-black/10 pt-4">
                    <Button
                      type="button"
                      variant="outline"
                      size="sm"
                      className="rounded-full"
                      aria-label={`Modifier l’adresse ${a.label ?? a.fullName}`}
                      onClick={() => setEditing({ mode: 'edit', id: a.id })}
                    >
                      <Pencil aria-hidden />
                      Modifier
                    </Button>
                    {!a.isDefault ? (
                      <Button
                        type="button"
                        variant="outline"
                        size="sm"
                        className="rounded-full"
                        disabled={makeDefault.isPending}
                        aria-label={`Utiliser ${a.label ?? a.fullName} par défaut`}
                        onClick={() => makeDefault.mutate(a)}
                      >
                        <Star aria-hidden />
                        Par défaut
                      </Button>
                    ) : null}
                    <Button
                      type="button"
                      variant="ghost"
                      size="sm"
                      className="ml-auto rounded-full text-black/60 hover:text-[#B42318]"
                      aria-label={`Supprimer l’adresse ${a.label ?? a.fullName}`}
                      onClick={() => setToDelete(a)}
                    >
                      <Trash2 aria-hidden />
                      Supprimer
                    </Button>
                  </div>
                </li>
              )
            )}
          </ul>
        </div>
      )}

      <ConfirmDialog
        open={toDelete !== null}
        onOpenChange={(open) => !open && setToDelete(null)}
        title="Supprimer cette adresse ?"
        description={
          toDelete
            ? `${formatAddress(toDelete)}. Vos commandes déjà passées ne changent pas.`
            : ''
        }
        confirmLabel="Supprimer"
        destructive
        pending={remove.isPending}
        onConfirm={() => toDelete && remove.mutate(toDelete.id)}
      />
    </section>
  )
}

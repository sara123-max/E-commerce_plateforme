import { useQuery } from '@tanstack/react-query'
import { Loader2 } from 'lucide-react'
import { apiClient } from '@/lib/api-client'
import { FormAlert } from '@/components/shared/FormAlert'
import { SignOutButton } from '@/features/auth/components/SignOutButton'

interface AdminStore {
  id: number
  name: string
  subdomain: string
  status: 'Active' | 'Suspended' | 'Closed'
  created: string
}

const statusLabels: Record<AdminStore['status'], string> = {
  Active: 'Active',
  Suspended: 'Suspendue',
  Closed: 'Fermée',
}

/** Temporary Super Admin home (Phase 2): list of every shop. The admin area is built later. */
export function AdminHomePage() {
  const stores = useQuery({
    queryKey: ['admin', 'stores'],
    queryFn: ({ signal }) =>
      apiClient.get<AdminStore[]>('/admin/stores', { signal }),
  })

  return (
    <div className="mx-auto max-w-5xl space-y-6 px-4 py-8">
      <div className="flex items-center justify-between gap-4">
        <div>
          <p className="text-primary text-xl font-semibold">TUNishop</p>
          <h1 className="text-2xl font-bold tracking-tight">
            Administration de la plateforme
          </h1>
        </div>
        <SignOutButton />
      </div>

      {stores.isPending ? (
        <p
          role="status"
          className="text-muted-foreground flex items-center gap-2"
        >
          <Loader2 className="size-4 animate-spin" aria-hidden />
          Chargement des boutiques…
        </p>
      ) : stores.isError ? (
        <FormAlert>{stores.error.message}</FormAlert>
      ) : (
        <div className="overflow-x-auto rounded-xl border">
          <table className="w-full text-sm">
            <caption className="sr-only">Boutiques de la plateforme</caption>
            <thead className="bg-muted/60 text-left">
              <tr>
                <th scope="col" className="px-4 py-3 font-medium">
                  Boutique
                </th>
                <th scope="col" className="px-4 py-3 font-medium">
                  Sous-domaine
                </th>
                <th scope="col" className="px-4 py-3 font-medium">
                  Statut
                </th>
                <th scope="col" className="px-4 py-3 font-medium">
                  Créée le
                </th>
              </tr>
            </thead>
            <tbody>
              {stores.data.map((store) => (
                <tr key={store.id} className="border-t">
                  <td className="px-4 py-3 font-medium">{store.name}</td>
                  <td className="text-muted-foreground px-4 py-3">
                    {store.subdomain}
                  </td>
                  <td className="px-4 py-3">{statusLabels[store.status]}</td>
                  <td className="text-muted-foreground px-4 py-3">
                    {new Date(store.created).toLocaleDateString('fr-TN')}
                  </td>
                </tr>
              ))}
              {stores.data.length === 0 ? (
                <tr>
                  <td
                    colSpan={4}
                    className="text-muted-foreground px-4 py-6 text-center"
                  >
                    Aucune boutique pour le moment.
                  </td>
                </tr>
              ) : null}
            </tbody>
          </table>
        </div>
      )}
    </div>
  )
}

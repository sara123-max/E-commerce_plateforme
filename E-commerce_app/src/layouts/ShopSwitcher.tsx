import { useNavigate } from 'react-router'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { DropdownMenu } from 'radix-ui'
import { Check, ExternalLink, Loader2 } from 'lucide-react'
import { toast } from 'sonner'
import { authApi } from '@/features/auth/api/auth-api'
import {
  roleLabels,
  type CurrentStore,
  type CurrentUser,
  type StoreRole,
} from '@/features/auth/api/types'
import { startSession } from '@/features/auth/session/session'
import { storefrontUrl } from '@/lib/shop-host'

/**
 * Account chip of the top bar (initials, name, role in the current shop). Its menu lists the shops of the account
 * and opens another one (switch shop, D52: the server checks the membership and issues a session for that shop),
 * and links to the shop's storefront.
 */
export function ShopSwitcher({
  user,
  store,
}: {
  user: CurrentUser
  store: CurrentStore
}) {
  const navigate = useNavigate()
  const queryClient = useQueryClient()
  // A Super Admin in a support access has no membership: nothing to list.
  const memberships = useQuery({
    queryKey: ['account', 'memberships'],
    queryFn: authApi.memberships,
    enabled: !store.isPlatformAccess,
    staleTime: 60_000,
  })
  const switchStore = useMutation({
    mutationFn: authApi.switchStore,
    onSuccess: (session) => {
      // Every cached figure belongs to the previous shop.
      queryClient.clear()
      startSession(session)
      navigate('/dashboard')
      toast.success(`Vous êtes dans la boutique ${session.store?.name ?? ''}.`)
    },
    onError: (error) => toast.error(error.message),
  })

  const role = store.role ? roleLabels[store.role] : 'Support plateforme'
  const active = (memberships.data ?? []).filter((m) => m.status === 'Active')
  // Until the list arrives (or for a support access), the current shop alone.
  const shops: {
    storeId: number
    storeName: string
    role: StoreRole | null
    isCurrent: boolean
  }[] =
    active.length > 0
      ? active
      : [
          {
            storeId: store.id,
            storeName: store.name,
            role: store.role,
            isCurrent: true,
          },
        ]

  return (
    <DropdownMenu.Root modal={false}>
      <DropdownMenu.Trigger
        aria-label={`Compte de ${user.fullName}, boutique ${store.name} : changer de boutique`}
        className="focus-visible:ring-ring/50 data-[state=open]:bg-muted flex items-center gap-3 rounded-xl p-1 text-left outline-none hover:bg-slate-50 focus-visible:ring-3 sm:pr-2"
      >
        <span
          aria-hidden
          className="bg-primary/10 text-primary flex size-10 shrink-0 items-center justify-center rounded-full text-sm font-semibold"
        >
          {switchStore.isPending ? (
            <Loader2 className="size-4 animate-spin" />
          ) : (
            initials(user.fullName)
          )}
        </span>
        <span className="hidden text-sm leading-tight sm:block">
          <span className="block font-semibold">{user.fullName}</span>
          <span className="text-muted-foreground block text-xs">{role}</span>
        </span>
      </DropdownMenu.Trigger>
      <DropdownMenu.Portal>
        <DropdownMenu.Content
          align="end"
          sideOffset={6}
          className="data-[state=open]:animate-in data-[state=open]:fade-in-0 z-50 w-64 rounded-xl border bg-white p-1 text-sm shadow-lg"
        >
          <DropdownMenu.Label className="text-muted-foreground px-2.5 pt-1.5 pb-1 text-xs font-medium">
            Mes boutiques
          </DropdownMenu.Label>
          {memberships.isPending && !store.isPlatformAccess ? (
            <p className="text-muted-foreground flex items-center gap-2 px-2.5 py-2">
              <Loader2 className="size-4 animate-spin" aria-hidden />
              Chargement…
            </p>
          ) : null}
          {shops.map((shop) => (
            <DropdownMenu.Item
              key={shop.storeId}
              disabled={switchStore.isPending}
              onSelect={() => {
                if (!shop.isCurrent) switchStore.mutate(shop.storeId)
              }}
              className="data-[highlighted]:bg-muted flex cursor-pointer items-center gap-2.5 rounded-lg px-2.5 py-2 outline-none select-none data-[disabled]:opacity-50"
            >
              <span
                aria-hidden
                className="flex size-7 shrink-0 items-center justify-center rounded-md bg-[var(--dash-soft)] text-xs font-bold text-[var(--dash-soft-ink)]"
              >
                {initials(shop.storeName)}
              </span>
              <span className="min-w-0 flex-1 leading-tight">
                <span className="block truncate font-medium">
                  {shop.storeName}
                </span>
                <span className="text-muted-foreground block truncate text-xs">
                  {shop.role ? roleLabels[shop.role] : role}
                </span>
              </span>
              {shop.isCurrent ? (
                <Check
                  className="text-primary size-4 shrink-0"
                  aria-label="Boutique actuelle"
                />
              ) : null}
            </DropdownMenu.Item>
          ))}
          <DropdownMenu.Separator className="bg-border mx-1 my-1 h-px" />
          <DropdownMenu.Item asChild>
            <a
              href={storefrontUrl(store.subdomain)}
              target="_blank"
              rel="noopener noreferrer"
              className="data-[highlighted]:bg-muted flex cursor-pointer items-center gap-2.5 rounded-lg px-2.5 py-2 outline-none select-none"
            >
              <ExternalLink className="size-4 shrink-0" aria-hidden />
              Voir la boutique en ligne
            </a>
          </DropdownMenu.Item>
        </DropdownMenu.Content>
      </DropdownMenu.Portal>
    </DropdownMenu.Root>
  )
}

function initials(name: string) {
  const parts = name.trim().split(/\s+/).filter(Boolean)
  const letters =
    parts.length > 1 ? parts[0][0] + parts[1][0] : parts[0]?.slice(0, 2)
  return (letters ?? '?').toUpperCase()
}

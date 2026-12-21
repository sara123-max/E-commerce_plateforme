import { useState } from 'react'
import { Link, useSearchParams } from 'react-router'
import { Button } from '@/components/ui/button'
import { FormAlert } from '@/components/shared/FormAlert'
import { PageHeader } from '@/components/shared/PageHeader'
import { Pagination } from '@/components/shared/Pagination'
import { AuditEntryDialog } from '@/features/audit/AuditEntryDialog'
import type { AuditLogEntry } from '@/features/audit/audit-api'
import {
  actionFamilies,
  actionLabel,
  entityLabel,
} from '@/features/audit/audit-labels'
import { formatDateTime } from '@/features/orders/order-labels'
import { cn } from '@/lib/utils'
import { usePlatformAudit } from '../admin-api'
import { AdminCard, AdminEmpty, AdminLoading } from '../admin-ui'
import { filterControlClass, thClass } from '../admin-labels'

const PAGE_SIZE = 25

/** The whole audit log (D49): every shop and the platform's own events. */
export function AdminAuditPage() {
  const [params, setParams] = useSearchParams()
  const action = params.get('action') ?? ''
  const scope = params.get('scope') ?? ''
  const storeId = Number(params.get('storeId')) || undefined
  const from = params.get('from') ?? ''
  const to = params.get('to') ?? ''
  const pageParam = Number(params.get('page'))
  const page = Number.isInteger(pageParam) && pageParam > 1 ? pageParam : 1
  const [open, setOpen] = useState<AuditLogEntry | null>(null)

  const log = usePlatformAudit({
    page,
    pageSize: PAGE_SIZE,
    action: action || undefined,
    storeId,
    platformOnly: scope === 'platform' || undefined,
    from: from ? new Date(`${from}T00:00:00`).toISOString() : undefined,
    to: to ? new Date(`${to}T23:59:59.999`).toISOString() : undefined,
  })
  const data = log.data

  function setParam(key: string, value: string) {
    setParams((current) => {
      const next = new URLSearchParams(current)
      if (value) next.set(key, value)
      else next.delete(key)
      if (key !== 'page') next.delete('page')
      return next
    })
  }

  return (
    <section>
      <PageHeader
        title="Journal d'audit"
        description="Toutes les actions enregistrées sur la plateforme. Les lignes ne peuvent être ni modifiées ni supprimées."
      />
      <AdminCard>
        <div role="search" className="mb-4 flex flex-wrap items-center gap-2">
          <select
            aria-label="Type d'action"
            value={action}
            onChange={(event) => setParam('action', event.target.value)}
            className={filterControlClass}
          >
            {actionFamilies.map((family) => (
              <option key={family.value} value={family.value}>
                {family.label}
              </option>
            ))}
            <option value="Plan.">Formules</option>
            <option value="Registration.">Inscriptions</option>
          </select>
          <select
            aria-label="Portée"
            value={scope}
            onChange={(event) => setParam('scope', event.target.value)}
            className={filterControlClass}
          >
            <option value="">Boutiques et plateforme</option>
            <option value="platform">Plateforme uniquement</option>
          </select>
          {storeId ? (
            <button
              type="button"
              onClick={() => setParam('storeId', '')}
              className="rounded-full bg-[#D9E1F1] px-3 py-1.5 text-sm text-[#1E2E4F]"
            >
              Boutique n° {storeId} ✕
            </button>
          ) : null}
          <label className="flex items-center gap-2 text-sm">
            Du
            <input
              type="date"
              value={from}
              max={to || undefined}
              onChange={(event) => setParam('from', event.target.value)}
              className={filterControlClass}
            />
          </label>
          <label className="flex items-center gap-2 text-sm">
            au
            <input
              type="date"
              value={to}
              min={from || undefined}
              onChange={(event) => setParam('to', event.target.value)}
              className={filterControlClass}
            />
          </label>
        </div>

        {log.isPending ? (
          <AdminLoading>Chargement du journal…</AdminLoading>
        ) : log.isError ? (
          <FormAlert>{log.error.message}</FormAlert>
        ) : data && data.items.length === 0 ? (
          <AdminEmpty>Aucune action enregistrée pour ces critères.</AdminEmpty>
        ) : data ? (
          <>
            <div
              className={cn(
                'overflow-x-auto',
                log.isPlaceholderData && 'opacity-60'
              )}
            >
              <table className="w-full text-sm">
                <caption className="sr-only">
                  Journal d'audit de la plateforme
                </caption>
                <thead className="bg-muted/60 text-left">
                  <tr>
                    <th scope="col" className={cn(thClass, 'rounded-l-lg')}>
                      Date
                    </th>
                    <th scope="col" className={thClass}>
                      Action
                    </th>
                    <th scope="col" className={thClass}>
                      Boutique
                    </th>
                    <th scope="col" className={thClass}>
                      Utilisateur
                    </th>
                    <th scope="col" className={thClass}>
                      Élément
                    </th>
                    <th scope="col" className={cn(thClass, 'rounded-r-lg')}>
                      <span className="sr-only">Détails</span>
                    </th>
                  </tr>
                </thead>
                <tbody>
                  {data.items.map((entry) => (
                    <tr key={entry.id} className="border-b last:border-0">
                      <td className="text-muted-foreground px-4 py-3 whitespace-nowrap">
                        {formatDateTime(entry.timestamp)}
                      </td>
                      <td className="px-4 py-3 font-medium">
                        {actionLabel(entry.action)}
                      </td>
                      <td className="px-4 py-3">
                        {entry.storeId ? (
                          <Link
                            to={`/admin/stores/${entry.storeId}`}
                            className="hover:underline"
                          >
                            {entry.storeName ?? `n° ${entry.storeId}`}
                          </Link>
                        ) : (
                          <span className="text-muted-foreground">
                            Plateforme
                          </span>
                        )}
                      </td>
                      <td className="px-4 py-3">
                        {entry.userName ??
                          (entry.userId ? 'Compte' : 'Système')}
                      </td>
                      <td className="px-4 py-3">
                        {entityLabel(entry.entityType, entry.entityId)}
                      </td>
                      <td className="px-4 py-3 text-right">
                        {entry.oldValues || entry.newValues ? (
                          <Button
                            variant="outline"
                            size="sm"
                            onClick={() => setOpen(entry)}
                            aria-label={`Détails : ${actionLabel(entry.action)} du ${formatDateTime(entry.timestamp)}`}
                          >
                            Détails
                          </Button>
                        ) : null}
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
              itemLabel="actions"
              onPageChange={(next) => setParam('page', String(next))}
            />
          </>
        ) : null}
      </AdminCard>
      <AuditEntryDialog entry={open} onClose={() => setOpen(null)} />
    </section>
  )
}

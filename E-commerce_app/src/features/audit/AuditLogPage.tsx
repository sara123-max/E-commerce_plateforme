import { useState } from 'react'
import { useSearchParams } from 'react-router'
import { History, Loader2 } from 'lucide-react'
import { Button } from '@/components/ui/button'
import { FormAlert } from '@/components/shared/FormAlert'
import { PageHeader } from '@/components/shared/PageHeader'
import { Pagination } from '@/components/shared/Pagination'
import { formatDateTime } from '@/features/orders/order-labels'
import { cn } from '@/lib/utils'
import { actionFamilies, actionLabel, entityLabel } from './audit-labels'
import { AuditEntryDialog } from './AuditEntryDialog'
import { useShopAuditLog, type AuditLogEntry } from './audit-api'

const PAGE_SIZE = 25

/** "2026-12-19" (local day) → the first / last moment of that day, as ISO. */
function dayStart(day: string) {
  return new Date(`${day}T00:00:00`).toISOString()
}
function dayEnd(day: string) {
  return new Date(`${day}T23:59:59.999`).toISOString()
}

const controlClass =
  'bg-muted/60 focus-visible:ring-ring/50 h-9 rounded-full border-0 px-3 text-sm outline-none focus-visible:ring-3'

/**
 * The shop's audit log (US-064…067, D49): who did what and when, with the old and new values of the changed
 * fields. Read-only (lines can never be changed); Owner and Administrator only (audit.read).
 */
export function AuditLogPage() {
  const [params, setParams] = useSearchParams()
  const action = params.get('action') ?? ''
  const from = params.get('from') ?? ''
  const to = params.get('to') ?? ''
  const pageParam = Number(params.get('page'))
  const page = Number.isInteger(pageParam) && pageParam > 1 ? pageParam : 1
  const [open, setOpen] = useState<AuditLogEntry | null>(null)

  const log = useShopAuditLog({
    page,
    pageSize: PAGE_SIZE,
    action: action || undefined,
    from: from ? dayStart(from) : undefined,
    to: to ? dayEnd(to) : undefined,
  })
  const data = log.data

  function setParam(key: 'action' | 'from' | 'to' | 'page', value: string) {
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
        description="Qui a fait quoi dans votre boutique, et quand. Les lignes ne peuvent être ni modifiées ni supprimées."
      />

      <div className="rounded-2xl bg-white p-4 shadow-sm md:p-6">
        <div role="search" className="mb-4 flex flex-wrap items-center gap-2">
          <select
            aria-label="Type d'action"
            value={action}
            onChange={(event) => setParam('action', event.target.value)}
            className={cn(controlClass, 'pr-8')}
          >
            {actionFamilies.map((family) => (
              <option key={family.value} value={family.value}>
                {family.label}
              </option>
            ))}
          </select>
          <label className="flex items-center gap-2 text-sm">
            Du
            <input
              type="date"
              value={from}
              max={to || undefined}
              onChange={(event) => setParam('from', event.target.value)}
              className={controlClass}
            />
          </label>
          <label className="flex items-center gap-2 text-sm">
            au
            <input
              type="date"
              value={to}
              min={from || undefined}
              onChange={(event) => setParam('to', event.target.value)}
              className={controlClass}
            />
          </label>
        </div>

        {log.isPending ? (
          <p
            role="status"
            className="text-muted-foreground flex items-center justify-center gap-2 py-16 text-sm"
          >
            <Loader2 className="size-4 animate-spin" aria-hidden />
            Chargement du journal…
          </p>
        ) : log.isError ? (
          <FormAlert>{log.error.message}</FormAlert>
        ) : data && data.items.length === 0 ? (
          <div className="flex flex-col items-center gap-3 py-16 text-center">
            <span className="bg-muted text-muted-foreground flex size-14 items-center justify-center rounded-2xl">
              <History className="size-7" aria-hidden />
            </span>
            <p className="font-semibold">
              Aucune action enregistrée pour ces critères.
            </p>
          </div>
        ) : data ? (
          <>
            <div
              className={cn(
                'overflow-x-auto',
                log.isPlaceholderData && 'opacity-60'
              )}
            >
              <table className="w-full text-sm">
                <caption className="sr-only">Journal d'audit</caption>
                <thead className="bg-muted/60 text-left">
                  <tr>
                    <th
                      scope="col"
                      className="rounded-l-lg px-4 py-3 font-semibold"
                    >
                      Date
                    </th>
                    <th scope="col" className="px-4 py-3 font-semibold">
                      Action
                    </th>
                    <th scope="col" className="px-4 py-3 font-semibold">
                      Utilisateur
                    </th>
                    <th scope="col" className="px-4 py-3 font-semibold">
                      Élément
                    </th>
                    <th scope="col" className="rounded-r-lg px-4 py-3">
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
                        {entry.userName ??
                          (entry.userId ? 'Membre de l’équipe' : 'Système')}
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
      </div>

      <AuditEntryDialog entry={open} onClose={() => setOpen(null)} />
    </section>
  )
}

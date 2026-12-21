import { Fragment, useState } from 'react'
import { Link, useSearchParams } from 'react-router'
import { ChevronDown, Search } from 'lucide-react'
import { FormAlert } from '@/components/shared/FormAlert'
import { PageHeader } from '@/components/shared/PageHeader'
import { Pagination } from '@/components/shared/Pagination'
import { StatusPill, type StatusTone } from '@/components/shared/StatusPill'
import { formatDateTime } from '@/features/orders/order-labels'
import { useDebouncedValue } from '@/hooks/use-debounced-value'
import { cn } from '@/lib/utils'
import { useSystemLogs, type LogLevel } from '../admin-api'
import { AdminCard, AdminEmpty, AdminLoading } from '../admin-ui'
import { filterControlClass, thClass } from '../admin-labels'

const PAGE_SIZE = 30

const levelLabels: Record<string, string> = {
  Warning: 'Avertissement',
  Error: 'Erreur',
  Critical: 'Critique',
}
const levelTones: Record<string, StatusTone> = {
  Warning: 'warning',
  Error: 'danger',
  Critical: 'danger',
}

/** System logs (US-063, D48): warnings and errors of the API, secrets removed, kept 30 days. */
export function AdminLogsPage() {
  const [params, setParams] = useSearchParams()
  const searchText = params.get('q') ?? ''
  const level = (params.get('level') ?? '') as LogLevel | ''
  const from = params.get('from') ?? ''
  const to = params.get('to') ?? ''
  const storeId = Number(params.get('storeId')) || undefined
  const pageParam = Number(params.get('page'))
  const page = Number.isInteger(pageParam) && pageParam > 1 ? pageParam : 1
  const search = useDebouncedValue(searchText.trim())
  const [expanded, setExpanded] = useState<number | null>(null)

  const logs = useSystemLogs({
    page,
    pageSize: PAGE_SIZE,
    level: level || undefined,
    storeId,
    search: search || undefined,
    from: from ? new Date(`${from}T00:00:00`).toISOString() : undefined,
    to: to ? new Date(`${to}T23:59:59.999`).toISOString() : undefined,
  })
  const data = logs.data

  function setParam(key: string, value: string) {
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

  return (
    <section>
      <PageHeader
        title="Journaux système"
        description="Avertissements et erreurs de l'API, sans mots de passe ni codes, conservés 30 jours."
      />
      <AdminCard>
        <div role="search" className="mb-4 flex flex-wrap items-center gap-2">
          <div className="relative min-w-52 flex-1 sm:max-w-sm">
            <Search
              className="text-muted-foreground pointer-events-none absolute top-1/2 left-3 size-4 -translate-y-1/2"
              aria-hidden
            />
            <input
              type="search"
              aria-label="Rechercher dans les journaux"
              placeholder="Message ou source"
              value={searchText}
              onChange={(event) => setParam('q', event.target.value)}
              className={cn(filterControlClass, 'w-full pl-9')}
            />
          </div>
          <select
            aria-label="Niveau"
            value={level}
            onChange={(event) => setParam('level', event.target.value)}
            className={filterControlClass}
          >
            <option value="">Tous les niveaux</option>
            <option value="Error">Erreurs et critiques</option>
            <option value="Critical">Critiques seulement</option>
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

        {logs.isPending ? (
          <AdminLoading>Chargement des journaux…</AdminLoading>
        ) : logs.isError ? (
          <FormAlert>{logs.error.message}</FormAlert>
        ) : data && data.items.length === 0 ? (
          <AdminEmpty>Aucune ligne pour ces critères.</AdminEmpty>
        ) : data ? (
          <>
            <div
              className={cn(
                'overflow-x-auto',
                logs.isPlaceholderData && 'opacity-60'
              )}
            >
              <table className="w-full text-sm">
                <caption className="sr-only">Journaux système</caption>
                <thead className="bg-muted/60 text-left">
                  <tr>
                    <th scope="col" className={cn(thClass, 'rounded-l-lg')}>
                      Date
                    </th>
                    <th scope="col" className={thClass}>
                      Niveau
                    </th>
                    <th scope="col" className={thClass}>
                      Message
                    </th>
                    <th scope="col" className={cn(thClass, 'rounded-r-lg')}>
                      Boutique
                    </th>
                  </tr>
                </thead>
                <tbody>
                  {data.items.map((line) => {
                    const open = expanded === line.id
                    return (
                      <Fragment key={line.id}>
                        <tr className="border-b align-top">
                          <td className="text-muted-foreground px-4 py-3 whitespace-nowrap">
                            {formatDateTime(line.timestamp)}
                          </td>
                          <td className="px-4 py-3">
                            <StatusPill
                              tone={levelTones[line.level] ?? 'neutral'}
                            >
                              {levelLabels[line.level] ?? line.level}
                            </StatusPill>
                          </td>
                          <td className="px-4 py-3">
                            <button
                              type="button"
                              onClick={() => setExpanded(open ? null : line.id)}
                              aria-expanded={open}
                              className="flex w-full items-start gap-2 text-left"
                            >
                              <ChevronDown
                                className={cn(
                                  'mt-0.5 size-4 shrink-0 transition-transform',
                                  open && 'rotate-180'
                                )}
                                aria-hidden
                              />
                              <span className={cn(!open && 'line-clamp-2')}>
                                {line.message}
                              </span>
                            </button>
                          </td>
                          <td className="px-4 py-3">
                            {line.storeId ? (
                              <Link
                                to={`/admin/stores/${line.storeId}`}
                                className="hover:underline"
                              >
                                {line.storeName ?? `n° ${line.storeId}`}
                              </Link>
                            ) : (
                              <span className="text-muted-foreground">—</span>
                            )}
                          </td>
                        </tr>
                        {open ? (
                          <tr className="border-b bg-[#F5F6FA]">
                            <td colSpan={4} className="px-4 py-3 text-xs">
                              <p>
                                <span className="font-semibold">Source :</span>{' '}
                                {line.category}
                              </p>
                              {line.requestPath ? (
                                <p>
                                  <span className="font-semibold">
                                    Requête :
                                  </span>{' '}
                                  {line.requestPath}
                                </p>
                              ) : null}
                              {line.exception ? (
                                <pre className="mt-2 overflow-x-auto rounded-lg bg-white p-3 whitespace-pre-wrap">
                                  {line.exception}
                                </pre>
                              ) : null}
                            </td>
                          </tr>
                        ) : null}
                      </Fragment>
                    )
                  })}
                </tbody>
              </table>
            </div>
            <Pagination
              page={data.page}
              pageSize={data.pageSize}
              total={data.total}
              totalPages={data.totalPages}
              itemLabel="lignes"
              onPageChange={(next) => setParam('page', String(next))}
            />
          </>
        ) : null}
      </AdminCard>
    </section>
  )
}

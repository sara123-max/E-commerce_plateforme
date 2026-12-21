import {
  Dialog,
  DialogContent,
  DialogDescription,
  DialogHeader,
  DialogTitle,
} from '@/components/ui/dialog'
import { formatDateTime } from '@/features/orders/order-labels'
import {
  actionLabel,
  entityLabel,
  formatValue,
  parseValues,
} from './audit-labels'
import type { AuditLogEntry } from './audit-api'

/** The values of one line: old → new for a change, the copy of a deleted record, or the recorded details. */
export function AuditEntryDialog({
  entry,
  onClose,
}: {
  entry: AuditLogEntry | null
  onClose: () => void
}) {
  const before = parseValues(entry?.oldValues ?? null)
  const after = parseValues(entry?.newValues ?? null)
  const fields = Array.from(
    new Set([...Object.keys(before ?? {}), ...Object.keys(after ?? {})])
  )

  return (
    <Dialog open={entry !== null} onOpenChange={(next) => !next && onClose()}>
      <DialogContent className="sm:max-w-2xl">
        <DialogHeader>
          <DialogTitle>{entry ? actionLabel(entry.action) : ''}</DialogTitle>
          <DialogDescription>
            {entry
              ? `${formatDateTime(entry.timestamp)} · ${entityLabel(entry.entityType, entry.entityId)}`
              : ''}
          </DialogDescription>
        </DialogHeader>
        {fields.length === 0 ? (
          <p className="text-muted-foreground text-sm">
            Aucun détail enregistré.
          </p>
        ) : (
          <div className="max-h-[60vh] overflow-auto">
            <table className="w-full text-sm">
              <caption className="sr-only">Valeurs enregistrées</caption>
              <thead className="text-muted-foreground text-left">
                <tr className="border-b">
                  <th scope="col" className="py-2 pr-4 font-medium">
                    Champ
                  </th>
                  {before ? (
                    <th scope="col" className="py-2 pr-4 font-medium">
                      Avant
                    </th>
                  ) : null}
                  {after ? (
                    <th scope="col" className="py-2 font-medium">
                      {before ? 'Après' : 'Valeur'}
                    </th>
                  ) : null}
                </tr>
              </thead>
              <tbody>
                {fields.map((field) => (
                  <tr key={field} className="border-b align-top last:border-0">
                    <th scope="row" className="py-2 pr-4 text-left font-medium">
                      {field}
                    </th>
                    {before ? (
                      <td className="py-2 pr-4 break-all text-[#C4261A]">
                        {formatValue(before[field])}
                      </td>
                    ) : null}
                    {after ? (
                      <td className="py-2 break-all text-[#00866F]">
                        {formatValue(after[field])}
                      </td>
                    ) : null}
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        )}
      </DialogContent>
    </Dialog>
  )
}

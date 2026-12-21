import { useState } from 'react'
import { Link, useSearchParams } from 'react-router'
import { Button } from '@/components/ui/button'
import { FormAlert } from '@/components/shared/FormAlert'
import { PageHeader } from '@/components/shared/PageHeader'
import { Pagination } from '@/components/shared/Pagination'
import { formatDateTime } from '@/features/orders/order-labels'
import { billingPeriodLabels } from '@/features/subscription/subscription-labels'
import { formatPrice } from '@/lib/money'
import { cn } from '@/lib/utils'
import { usePendingPayments } from '../admin-api'
import { AdminCard, AdminEmpty, AdminLoading } from '../admin-ui'
import { thClass } from '../admin-labels'
import {
  ConfirmPaymentDialog,
  type PaymentToConfirm,
} from '../ConfirmPaymentDialog'

/** Requests waiting for their offline payment (US-061, D41), oldest first, each with its confirmation. */
export function AdminPaymentsPage() {
  const [params, setParams] = useSearchParams()
  const pageParam = Number(params.get('page'))
  const page = Number.isInteger(pageParam) && pageParam > 1 ? pageParam : 1
  const pending = usePendingPayments(page)
  const [paying, setPaying] = useState<PaymentToConfirm | null>(null)
  const data = pending.data

  return (
    <section>
      <PageHeader
        title="Paiements en attente"
        description="Demandes de formule à confirmer dès réception du paiement (virement, espèces, chèque)."
      />
      <AdminCard>
        {pending.isPending ? (
          <AdminLoading>Chargement des demandes…</AdminLoading>
        ) : pending.isError ? (
          <FormAlert>{pending.error.message}</FormAlert>
        ) : data && data.items.length === 0 ? (
          <AdminEmpty>Aucun paiement en attente.</AdminEmpty>
        ) : data ? (
          <>
            <div
              className={cn(
                'overflow-x-auto',
                pending.isPlaceholderData && 'opacity-60'
              )}
            >
              <table className="w-full text-sm">
                <caption className="sr-only">Paiements en attente</caption>
                <thead className="bg-muted/60 text-left">
                  <tr>
                    <th scope="col" className={cn(thClass, 'rounded-l-lg')}>
                      Boutique
                    </th>
                    <th scope="col" className={thClass}>
                      Formule
                    </th>
                    <th scope="col" className={cn(thClass, 'text-right')}>
                      Montant
                    </th>
                    <th scope="col" className={thClass}>
                      Demandée le
                    </th>
                    <th scope="col" className={cn(thClass, 'rounded-r-lg')}>
                      <span className="sr-only">Action</span>
                    </th>
                  </tr>
                </thead>
                <tbody>
                  {data.items.map((row) => (
                    <tr key={row.id} className="border-b last:border-0">
                      <td className="px-4 py-3">
                        <Link
                          to={`/admin/stores/${row.storeId}`}
                          className="font-semibold hover:underline"
                        >
                          {row.storeName}
                        </Link>
                        <p className="text-muted-foreground text-xs">
                          {row.storeSubdomain}
                        </p>
                      </td>
                      <td className="px-4 py-3">
                        {row.planName}
                        {row.billingPeriod
                          ? ` · ${billingPeriodLabels[row.billingPeriod]}`
                          : ''}
                      </td>
                      <td className="px-4 py-3 text-right font-semibold tabular-nums">
                        {row.price !== null ? formatPrice(row.price) : '—'}
                      </td>
                      <td className="text-muted-foreground px-4 py-3">
                        {row.requestedAt
                          ? formatDateTime(row.requestedAt)
                          : '—'}
                      </td>
                      <td className="px-4 py-3 text-right">
                        <Button
                          onClick={() =>
                            setPaying({
                              id: row.id,
                              storeName: row.storeName,
                              planName: row.planName,
                              billingPeriod: row.billingPeriod,
                              price: row.price,
                            })
                          }
                          aria-label={`Confirmer le paiement de ${row.storeName}`}
                        >
                          Confirmer
                        </Button>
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
              itemLabel="demandes"
              onPageChange={(next) => setParams({ page: String(next) })}
            />
          </>
        ) : null}
      </AdminCard>
      <ConfirmPaymentDialog payment={paying} onClose={() => setPaying(null)} />
    </section>
  )
}

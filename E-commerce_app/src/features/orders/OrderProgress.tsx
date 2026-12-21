import { Fragment } from 'react'
import {
  orderStatusColors,
  orderStatusLabels,
  orderSteps,
} from './order-labels'
import type { MerchantOrder } from './orders-api'
import { OrderStatusPill } from './OrderStatusPill'

/**
 * Where the order is on its path (D29): the five steps linked by dots, the reached ones in colour, the next
 * ones in grey. A cancelled or returned order also shows that exceptional state after the steps it reached.
 */
export function OrderProgress({ order }: { order: MerchantOrder }) {
  const reached = new Set(order.history.map((step) => step.toStatus))
  const exceptional =
    order.status === 'Cancelled' || order.status === 'Returned'
      ? order.status
      : null

  return (
    // Padding: room for the halo of the current step (the scroll box would cut it).
    <div className="overflow-x-auto p-1.5">
      <ol
        aria-label="Avancement de la commande"
        className="flex min-w-max items-center"
      >
        {orderSteps.map((step, index) => {
          const done = reached.has(step)
          const current = step === order.status
          return (
            <Fragment key={step}>
              {index > 0 ? (
                <li aria-hidden className="mx-1.5 flex items-center">
                  <span
                    className="block size-2 rounded-full"
                    style={{
                      backgroundColor: done
                        ? orderStatusColors[orderSteps[index - 1]].text
                        : '#CBD5E1',
                    }}
                  />
                </li>
              ) : null}
              <li
                aria-current={current ? 'step' : undefined}
                className="flex items-center"
              >
                <OrderStatusPill
                  status={step}
                  size="md"
                  muted={!done}
                  current={current}
                />
                <span className="sr-only">
                  {current
                    ? ' (étape actuelle)'
                    : done
                      ? ' (fait)'
                      : ' (à venir)'}
                </span>
              </li>
            </Fragment>
          )
        })}
        {exceptional ? (
          <li className="ml-3 flex items-center gap-2">
            <span aria-hidden className="h-px w-4 bg-slate-300" />
            <OrderStatusPill status={exceptional} size="md" current />
            <span className="sr-only">
              {` (${orderStatusLabels[exceptional]} : étape actuelle)`}
            </span>
          </li>
        ) : null}
      </ol>
    </div>
  )
}

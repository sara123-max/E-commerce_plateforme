import { useState } from 'react'
import { Link } from 'react-router'
import { ChevronLeft, ChevronRight, Loader2, Package } from 'lucide-react'
import { Button } from '@/components/ui/button'
import { formatPrice } from '@/lib/money'
import { OrderStatusBadge } from '../orders/OrderStatusBadge'
import { formatOrderDate, useMyOrders } from '../orders/orders-api'

/** Mes commandes (US-046): the customer's orders in this shop, most recent first. */
export function OrdersPage() {
  const [page, setPage] = useState(1)
  const orders = useMyOrders(page)

  return (
    <section aria-labelledby="orders-title">
      <h2 id="orders-title" className="mb-4 text-2xl font-bold">
        Mes commandes
      </h2>

      {orders.isPending ? (
        <p
          role="status"
          className="flex items-center gap-2 py-12 text-black/60"
        >
          <Loader2 className="size-5 animate-spin" aria-hidden />
          Chargement de vos commandes…
        </p>
      ) : orders.isError ? (
        <div className="space-y-3 py-6">
          <p role="alert" className="text-black/60">
            {orders.error.message}
          </p>
          <Button
            variant="outline"
            className="rounded-full"
            onClick={() => orders.refetch()}
          >
            Réessayer
          </Button>
        </div>
      ) : orders.data.items.length === 0 ? (
        <div className="flex flex-col items-center gap-3 rounded-2xl border border-black/10 px-6 py-14 text-center">
          <span className="flex size-16 items-center justify-center rounded-full bg-[#F0F0F0]">
            <Package className="size-7 text-black/50" aria-hidden />
          </span>
          <p className="text-lg font-bold">
            Vous n’avez pas encore de commande
          </p>
          <p className="max-w-sm text-sm text-black/60">
            Vos commandes et leur suivi apparaîtront ici.
          </p>
          <Button
            asChild
            className="mt-2 h-11 rounded-full bg-black px-8 text-white hover:bg-black/80"
          >
            <Link to="/products">Découvrir la boutique</Link>
          </Button>
        </div>
      ) : (
        <>
          <ul className="space-y-3" aria-label="Commandes">
            {orders.data.items.map((order) => (
              <li key={order.number}>
                <Link
                  to={`/account/orders/${order.number}`}
                  className="group flex flex-wrap items-center gap-x-6 gap-y-3 rounded-2xl border border-black/10 p-4 transition-colors hover:border-black md:p-5"
                >
                  <span className="min-w-0 flex-1">
                    <span className="block font-bold">
                      Commande {order.reference}
                    </span>
                    <span className="block text-sm text-black/60">
                      {formatOrderDate(order.placedAt)} · {order.itemCount}{' '}
                      article{order.itemCount > 1 ? 's' : ''}
                    </span>
                  </span>
                  <OrderStatusBadge status={order.status} />
                  <span className="w-28 text-right font-bold tabular-nums">
                    {formatPrice(order.total)}
                  </span>
                  <ChevronRight
                    className="size-5 text-black/40 transition-transform group-hover:translate-x-0.5"
                    aria-hidden
                  />
                </Link>
              </li>
            ))}
          </ul>

          {orders.data.totalPages > 1 ? (
            <nav
              aria-label="Pages"
              className="mt-6 flex items-center justify-between text-sm"
            >
              <Button
                variant="outline"
                className="rounded-full"
                disabled={page <= 1}
                onClick={() => setPage((p) => p - 1)}
              >
                <ChevronLeft aria-hidden />
                Précédentes
              </Button>
              <span className="text-black/60">
                Page {orders.data.page} sur {orders.data.totalPages}
              </span>
              <Button
                variant="outline"
                className="rounded-full"
                disabled={page >= orders.data.totalPages}
                onClick={() => setPage((p) => p + 1)}
              >
                Suivantes
                <ChevronRight aria-hidden />
              </Button>
            </nav>
          ) : null}
        </>
      )}
    </section>
  )
}

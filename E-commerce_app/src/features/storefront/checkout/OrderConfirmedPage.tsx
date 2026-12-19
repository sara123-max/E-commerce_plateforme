import { Link, useParams } from 'react-router'
import { CheckCircle2, Loader2 } from 'lucide-react'
import { Button } from '@/components/ui/button'
import { formatPrice } from '@/lib/money'
import { cn } from '@/lib/utils'
import { shopContainer } from '../layout/shop-context'
import { useMyOrder } from '../orders/orders-api'
import { ShopPageNotFound } from '../pages/ShopPageNotFound'

/** "Thank you" page after checkout: order number, total to pay on delivery, address and delivery. */
export function OrderConfirmedPage() {
  const number = Number(useParams().number)
  const order = useMyOrder(number)

  if (!Number.isInteger(number) || number <= 0 || order.isError) {
    return (
      <ShopPageNotFound
        title="Commande introuvable"
        text="Cette commande n’existe pas dans votre compte."
      />
    )
  }

  if (order.isPending) {
    return (
      <p
        role="status"
        className={cn(
          shopContainer,
          'flex items-center gap-2 py-24 text-black/60'
        )}
      >
        <Loader2 className="size-5 animate-spin" aria-hidden />
        Chargement…
      </p>
    )
  }

  const o = order.data
  return (
    <div className={cn(shopContainer, 'flex justify-center py-12')}>
      <section className="w-full max-w-xl rounded-2xl border border-black/10 p-6 text-center md:p-10">
        <CheckCircle2 className="mx-auto size-14 text-green-600" aria-hidden />
        <h1 className="mt-4 text-3xl font-black uppercase">
          Merci pour votre commande !
        </h1>
        <p className="mt-3 text-black/60">
          Votre commande <strong className="text-black">{o.reference}</strong> a
          bien été enregistrée. La boutique va la confirmer et vous contacter
          pour la livraison.
        </p>

        <dl className="mt-8 space-y-3 rounded-xl bg-[#F0F0F0] p-5 text-left text-sm">
          <div className="flex justify-between gap-4">
            <dt className="text-black/60">À payer à la livraison</dt>
            <dd className="text-lg font-bold">{formatPrice(o.total)}</dd>
          </div>
          <div className="flex justify-between gap-4">
            <dt className="text-black/60">Livraison</dt>
            <dd className="text-right">
              {o.deliveryMethodName}
              {o.deliveryEstimatedDelay ? ` · ${o.deliveryEstimatedDelay}` : ''}
            </dd>
          </div>
          <div className="flex justify-between gap-4">
            <dt className="text-black/60">Adresse</dt>
            <dd className="text-right">
              {o.shippingAddress.fullName}, {o.shippingAddress.street},{' '}
              {o.shippingAddress.city} ({o.shippingAddress.governorate})
            </dd>
          </div>
        </dl>

        <div className="mt-8 flex flex-col gap-3 sm:flex-row sm:justify-center">
          <Button
            asChild
            className="h-11 rounded-full bg-black px-8 text-white hover:bg-black/80"
          >
            <Link to={`/account/orders/${o.number}`}>Suivre ma commande</Link>
          </Button>
          <Button asChild variant="outline" className="h-11 rounded-full px-8">
            <Link to="/products">Continuer mes achats</Link>
          </Button>
        </div>
      </section>
    </div>
  )
}

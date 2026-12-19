import { Link } from 'react-router'
import { cn } from '@/lib/utils'
import { shopContainer } from '../layout/shop-context'

export function ShopPageNotFound({
  title = 'Page introuvable',
  text = 'Cette page n’existe pas ou plus.',
}: {
  title?: string
  text?: string
}) {
  return (
    <div className={cn(shopContainer, 'py-24 text-center')}>
      <h1 className="text-3xl font-black uppercase">{title}</h1>
      <p className="mt-3 text-black/60">{text}</p>
      <Link to="/products" className="mt-8 inline-block underline">
        Retour à la boutique
      </Link>
    </div>
  )
}

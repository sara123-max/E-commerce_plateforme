import type { ReactNode } from 'react'
import { cn } from '@/lib/utils'
import { shopContainer } from '../layout/shop-context'

/** Frame of the customer login / sign-up / password pages (storefront style). */
export function CustomerAuthCard({
  title,
  intro,
  children,
  footer,
}: {
  title: string
  intro?: ReactNode
  children: ReactNode
  footer?: ReactNode
}) {
  return (
    <div className={cn(shopContainer, 'flex justify-center py-12 md:py-16')}>
      <section className="w-full max-w-md rounded-2xl border border-black/10 p-6 md:p-8">
        <h1 className="text-3xl font-black uppercase">{title}</h1>
        {intro ? <div className="mt-2 text-black/60">{intro}</div> : null}
        <div className="mt-6">{children}</div>
        {footer ? (
          <div className="mt-6 text-center text-sm text-black/60">{footer}</div>
        ) : null}
      </section>
    </div>
  )
}

/** Black pill button of the storefront (for SubmitButton / Button className). */
export const shopButton =
  'h-11 rounded-full bg-black text-base text-white hover:bg-black/80'

import type { ReactNode } from 'react'
import { Link } from 'react-router'
import { TuniShopLogo } from '@/components/shared/TuniShopLogo'

/** White card of the authentication pages: TUNIshop wordmark, small heading, big title. */
export function AuthCard({
  eyebrow,
  title,
  hiddenTitle,
  progress,
  description,
  children,
  footer,
}: {
  /** Small text above the title, e.g. "Bon retour !" or "Étape 1 sur 3 — …". */
  eyebrow?: string
  title?: string
  /** Page heading for screen readers when the design shows no big title (sign-up steps). */
  hiddenTitle?: string
  /** Shown under the eyebrow, e.g. the sign-up step bar. */
  progress?: ReactNode
  description?: ReactNode
  children: ReactNode
  /** Bottom line, e.g. "Vous n'avez pas de compte ? …". */
  footer?: ReactNode
}) {
  return (
    <div className="bg-card text-card-foreground rounded-2xl border p-6 shadow-[0_8px_30px_rgb(0_0_0/0.06)] sm:p-8">
      <Link
        to="/"
        className="text-primary inline-flex text-2xl font-semibold tracking-tight"
      >
        <TuniShopLogo markClassName="size-9" />
      </Link>
      {eyebrow ? (
        <p className="text-muted-foreground mt-5 text-sm">{eyebrow}</p>
      ) : null}
      {title ? (
        <h1 className="mt-1 text-3xl font-bold tracking-tight">{title}</h1>
      ) : hiddenTitle ? (
        <h1 className="sr-only">{hiddenTitle}</h1>
      ) : null}
      {progress ? <div className="mt-3">{progress}</div> : null}
      {description ? (
        <div className="text-muted-foreground mt-2 text-sm">{description}</div>
      ) : null}
      <div className="mt-6">{children}</div>
      {footer ? (
        <p className="text-muted-foreground mt-6 text-center text-sm">
          {footer}
        </p>
      ) : null}
    </div>
  )
}

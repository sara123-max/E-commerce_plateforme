import { useSession } from '@/features/auth/session/use-session'
import { roleLabels } from '@/features/auth/api/types'
import {
  Card,
  CardContent,
  CardDescription,
  CardHeader,
  CardTitle,
} from '@/components/ui/card'

/** Temporary dashboard home: replaced by the Figma dashboard (KPIs, charts) in the statistics phase. */
export function DashboardHomePage() {
  const session = useSession()
  if (session.status !== 'authenticated' || !session.session.store) {
    return null
  }
  const { user, store } = session.session

  return (
    <section className="space-y-6">
      <h1 className="text-2xl font-bold tracking-tight">
        Bonjour {user.fullName}
      </h1>
      <Card className="max-w-xl border-0 shadow-sm ring-0">
        <CardHeader>
          <CardTitle>{store.name}</CardTitle>
          <CardDescription>
            {store.subdomain}.tunishop.com ·{' '}
            {store.role ? roleLabels[store.role] : ''}
          </CardDescription>
        </CardHeader>
        <CardContent className="text-muted-foreground text-sm">
          Votre boutique est créée et votre période d'essai de 14 jours a
          commencé. Commencez par organiser votre catalogue dans le menu
          Catégories. Les commandes et les clients arriveront dans les
          prochaines étapes.
        </CardContent>
      </Card>
    </section>
  )
}

import { useState } from 'react'
import { Pencil, Plus } from 'lucide-react'
import { toast } from 'sonner'
import { Button } from '@/components/ui/button'
import { ConfirmDialog } from '@/components/shared/ConfirmDialog'
import { FormAlert } from '@/components/shared/FormAlert'
import { PageHeader } from '@/components/shared/PageHeader'
import { StatusPill } from '@/components/shared/StatusPill'
import {
  productLimitLabel,
  userLimitLabel,
} from '@/features/subscription/subscription-labels'
import { formatPrice } from '@/lib/money'
import { cn } from '@/lib/utils'
import { useAdminMutations, useAdminPlans, type AdminPlan } from '../admin-api'
import { AdminCard, AdminEmpty, AdminLoading } from '../admin-ui'
import { thClass } from '../admin-labels'
import { PlanFormDialog } from '../PlanFormDialog'

/** The SaaS plans (US-055, D42): create, change, offer or withdraw. Plans are never deleted. */
export function AdminPlansPage() {
  const plans = useAdminPlans()
  const { setPlanActive } = useAdminMutations()
  const [editing, setEditing] = useState<AdminPlan | null | undefined>()
  const [toggling, setToggling] = useState<AdminPlan | null>(null)

  async function confirmToggle() {
    if (!toggling) return
    const next = !toggling.plan.isActive
    try {
      await setPlanActive.mutateAsync({ id: toggling.plan.id, isActive: next })
      toast.success(
        `Formule ${toggling.plan.name} ${next ? 'proposée' : 'retirée'}.`
      )
    } catch (caught) {
      toast.error(
        caught instanceof Error ? caught.message : 'Changement impossible.'
      )
    } finally {
      setToggling(null)
    }
  }

  return (
    <section>
      <PageHeader
        title="Formules"
        description="Les formules proposées aux boutiques. Une formule n'est jamais supprimée : retirez-la pour ne plus la proposer."
        actions={
          <Button size="lg" onClick={() => setEditing(null)}>
            <Plus aria-hidden />
            Nouvelle formule
          </Button>
        }
      />
      <AdminCard>
        {plans.isPending ? (
          <AdminLoading>Chargement des formules…</AdminLoading>
        ) : plans.isError ? (
          <FormAlert>{plans.error.message}</FormAlert>
        ) : plans.data.length === 0 ? (
          <AdminEmpty>Aucune formule pour le moment.</AdminEmpty>
        ) : (
          <div className="overflow-x-auto">
            <table className="w-full text-sm">
              <caption className="sr-only">Formules</caption>
              <thead className="bg-muted/60 text-left">
                <tr>
                  <th scope="col" className={cn(thClass, 'rounded-l-lg')}>
                    Formule
                  </th>
                  <th scope="col" className={cn(thClass, 'text-right')}>
                    Mensuel
                  </th>
                  <th scope="col" className={cn(thClass, 'text-right')}>
                    Annuel
                  </th>
                  <th scope="col" className={thClass}>
                    Limites
                  </th>
                  <th scope="col" className={thClass}>
                    Boutiques
                  </th>
                  <th scope="col" className={thClass}>
                    Statut
                  </th>
                  <th scope="col" className={cn(thClass, 'rounded-r-lg')}>
                    <span className="sr-only">Actions</span>
                  </th>
                </tr>
              </thead>
              <tbody>
                {plans.data.map((row) => (
                  <tr key={row.plan.id} className="border-b last:border-0">
                    <td className="px-4 py-3 font-semibold">{row.plan.name}</td>
                    <td className="px-4 py-3 text-right tabular-nums">
                      {formatPrice(row.plan.monthlyPrice)}
                    </td>
                    <td className="px-4 py-3 text-right tabular-nums">
                      {formatPrice(row.plan.yearlyPrice)}
                    </td>
                    <td className="text-muted-foreground px-4 py-3">
                      {productLimitLabel(row.plan.maxProducts)} ·{' '}
                      {userLimitLabel(row.plan.maxUsers)}
                    </td>
                    <td className="px-4 py-3">
                      {row.activeSubscriptions} abonnée
                      {row.activeSubscriptions > 1 ? 's' : ''}
                      {row.pendingRequests > 0 ? (
                        <span className="text-muted-foreground">
                          {' '}
                          · {row.pendingRequests} en attente
                        </span>
                      ) : null}
                    </td>
                    <td className="px-4 py-3">
                      <StatusPill
                        tone={row.plan.isActive ? 'success' : 'neutral'}
                      >
                        {row.plan.isActive ? 'Proposée' : 'Retirée'}
                      </StatusPill>
                    </td>
                    <td className="px-4 py-3">
                      <div className="flex justify-end gap-2">
                        <Button
                          variant="outline"
                          size="sm"
                          onClick={() => setEditing(row)}
                          aria-label={`Modifier ${row.plan.name}`}
                        >
                          <Pencil aria-hidden />
                        </Button>
                        <Button
                          variant="outline"
                          size="sm"
                          onClick={() => setToggling(row)}
                        >
                          {row.plan.isActive ? 'Retirer' : 'Proposer'}
                        </Button>
                      </div>
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        )}
      </AdminCard>

      <PlanFormDialog plan={editing} onClose={() => setEditing(undefined)} />
      <ConfirmDialog
        open={toggling !== null}
        onOpenChange={(open) => !open && setToggling(null)}
        title={
          toggling
            ? `${toggling.plan.isActive ? 'Retirer' : 'Proposer'} la formule ${toggling.plan.name} ?`
            : ''
        }
        description={
          toggling?.plan.isActive
            ? 'Elle ne pourra plus être choisie. Les boutiques qui l’ont gardent leur période jusqu’à son terme.'
            : 'Elle pourra de nouveau être choisie par les boutiques.'
        }
        confirmLabel={toggling?.plan.isActive ? 'Retirer' : 'Proposer'}
        pending={setPlanActive.isPending}
        onConfirm={confirmToggle}
      />
    </section>
  )
}

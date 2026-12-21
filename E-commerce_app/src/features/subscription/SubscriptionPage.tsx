import { useState, type ReactNode } from 'react'
import {
  Check,
  Clock,
  CreditCard,
  Loader2,
  Package,
  Users,
  type LucideIcon,
} from 'lucide-react'
import { toast } from 'sonner'
import { Button } from '@/components/ui/button'
import { ConfirmDialog } from '@/components/shared/ConfirmDialog'
import { FormAlert } from '@/components/shared/FormAlert'
import { PageHeader } from '@/components/shared/PageHeader'
import { StatusPill, type StatusTone } from '@/components/shared/StatusPill'
import { useCan } from '@/features/auth/session/use-can'
import { formatDate } from '@/features/orders/order-labels'
import { formatPrice } from '@/lib/money'
import { Permissions } from '@/lib/permissions'
import { cn } from '@/lib/utils'
import {
  billingPeriodLabels,
  daysLeft,
  formatPlanPrice,
  periodEnd,
  planPrice,
  productLimitLabel,
  subscriptionName,
  subscriptionStatus,
  userLimitLabel,
} from './subscription-labels'
import {
  useCurrentSubscription,
  usePlans,
  useSubscriptionHistory,
  useSubscriptionMutations,
  type BillingPeriod,
  type CurrentSubscription,
  type Plan,
  type Subscription,
} from './subscription-api'

type PendingAction =
  | { kind: 'request'; plan: Plan; period: BillingPeriod }
  | { kind: 'renew' }
  | { kind: 'cancel' }
  | { kind: 'withdraw' }

/**
 * The shop's subscription (US-055…058, D41–D46): current trial or plan, limits used, a request waiting for its
 * offline payment, the plans to choose from, and the history. Only the Owner (subscription.manage) can act;
 * every role can read.
 */
export function SubscriptionPage() {
  const canManage = useCan(Permissions.SubscriptionManage)
  const state = useCurrentSubscription()
  const plans = usePlans()
  const [period, setPeriod] = useState<BillingPeriod>('Monthly')
  const [action, setAction] = useState<PendingAction | null>(null)
  const mutations = useSubscriptionMutations()

  const pending =
    mutations.request.isPending ||
    mutations.renew.isPending ||
    mutations.cancel.isPending ||
    mutations.withdraw.isPending

  async function confirm() {
    if (!action) return
    try {
      switch (action.kind) {
        case 'request':
          await mutations.request.mutateAsync({
            planId: action.plan.id,
            billingPeriod: action.period,
          })
          toast.success(
            `Demande envoyée : formule ${action.plan.name}. Elle sera activée dès la confirmation de votre paiement.`
          )
          break
        case 'renew':
          await mutations.renew.mutateAsync(undefined)
          toast.success(
            'Demande de renouvellement envoyée. Elle sera activée dès la confirmation de votre paiement.'
          )
          break
        case 'cancel':
          await mutations.cancel.mutateAsync()
          toast.success('Résiliation enregistrée.')
          break
        case 'withdraw':
          await mutations.withdraw.mutateAsync()
          toast.success('Demande annulée.')
          break
      }
    } catch (caught) {
      toast.error(
        caught instanceof Error ? caught.message : 'Action impossible.'
      )
    } finally {
      setAction(null)
    }
  }

  return (
    <section className="space-y-6">
      <PageHeader
        title="Abonnement"
        description="Votre formule, vos limites et vos demandes de paiement."
      />

      {state.isPending ? (
        <Loading>Chargement de votre abonnement…</Loading>
      ) : state.isError ? (
        <FormAlert>{state.error.message}</FormAlert>
      ) : (
        <>
          <Card>
            <div className="mb-5 flex flex-wrap items-center justify-between gap-3">
              <h2 className="text-lg font-semibold">Choisir une formule</h2>
              <PeriodSwitch value={period} onChange={setPeriod} />
            </div>
            {!canManage ? (
              <p className="text-muted-foreground mb-4 text-sm">
                Seul le propriétaire de la boutique peut changer de formule.
              </p>
            ) : !state.data.canRequest ? (
              <p className="text-muted-foreground mb-4 text-sm">
                {state.data.pending
                  ? 'Une demande attend déjà la confirmation de son paiement.'
                  : state.data.next
                    ? 'Votre prochaine période est déjà payée.'
                    : 'Votre résiliation est enregistrée : aucune nouvelle demande possible.'}
              </p>
            ) : null}
            {plans.isPending ? (
              <Loading>Chargement des formules…</Loading>
            ) : plans.isError ? (
              <FormAlert>{plans.error.message}</FormAlert>
            ) : (
              <ul className="grid gap-5 pt-1 md:grid-cols-3">
                {plans.data.map((plan, index) => (
                  <PlanCard
                    key={plan.id}
                    plan={plan}
                    index={index}
                    period={period}
                    current={
                      state.data.current?.planId === plan.id &&
                      !state.data.current.isTrial
                    }
                    disabled={!canManage || !state.data.canRequest}
                    onChoose={() =>
                      setAction({ kind: 'request', plan, period })
                    }
                  />
                ))}
              </ul>
            )}
          </Card>

          {/* Below the plans: the history on the left, the current plan and
              the requests on the right (stacked on small screens, the
              current plan first). */}
          <div className="grid items-stretch gap-6 xl:grid-cols-2">
            <div className="space-y-6">
              <CurrentCard
                state={state.data}
                canManage={canManage}
                onRenew={() => setAction({ kind: 'renew' })}
                onCancel={() => setAction({ kind: 'cancel' })}
              />
              {state.data.next ? <NextCard next={state.data.next} /> : null}
              {state.data.pending ? (
                <PendingCard
                  request={state.data.pending}
                  canManage={canManage}
                  onWithdraw={() => setAction({ kind: 'withdraw' })}
                />
              ) : null}
            </div>
            <HistoryCard className="xl:order-first" />
          </div>
        </>
      )}

      <ConfirmDialog
        open={action !== null}
        onOpenChange={(open) => !open && setAction(null)}
        title={action ? confirmTitle(action) : ''}
        description={
          action && state.data ? confirmText(action, state.data) : ''
        }
        confirmLabel={action ? confirmLabel(action) : ''}
        destructive={action?.kind === 'cancel'}
        pending={pending}
        onConfirm={confirm}
      />
    </section>
  )
}

function CurrentCard({
  state,
  canManage,
  onRenew,
  onCancel,
}: {
  state: CurrentSubscription
  canManage: boolean
  onRenew: () => void
  onCancel: () => void
}) {
  const current = state.current

  if (!current) {
    return (
      <Card className="border-l-4 border-l-amber-400">
        <p className="text-xs font-semibold tracking-wider text-slate-400 uppercase">
          Formule actuelle
        </p>
        <h2 className="mt-1 text-2xl font-bold tracking-tight">
          Aucune formule active
        </h2>
        <p className="text-muted-foreground mt-2 text-sm">
          Votre essai gratuit ou votre abonnement est terminé. Votre boutique
          est fermée au public et le tableau de bord est en lecture seule. Vos
          données sont conservées : choisissez une formule pour tout réactiver.
        </p>
        <Usage state={state} />
        {canManage && state.canRenew ? (
          <div className="mt-5">
            <Button size="lg" onClick={onRenew}>
              Renouveler ma dernière formule
            </Button>
          </div>
        ) : null}
      </Card>
    )
  }

  const status = subscriptionStatus(current)
  const end = periodEnd(current)
  const left = end ? daysLeft(end) : null

  return (
    <Card>
      <div className="flex flex-wrap items-start justify-between gap-4">
        <div className="space-y-2">
          <p className="text-xs font-semibold tracking-wider text-slate-400 uppercase">
            Formule actuelle
          </p>
          <div className="flex flex-wrap items-center gap-3">
            <h2 className="text-2xl font-bold tracking-tight md:text-[1.75rem]">
              {subscriptionName(current)}
            </h2>
            <DotBadge tone={status.tone}>{status.label}</DotBadge>
          </div>
          {current.price !== null && current.billingPeriod ? (
            <p className="text-sm text-slate-600">
              {formatPlanPrice(current.price, current.billingPeriod)}
            </p>
          ) : null}
        </div>
        {end ? (
          <div className="flex flex-col items-end gap-2 text-sm">
            <p className="font-semibold">
              {current.cancellationRequestedAt
                ? `Active jusqu'au ${formatDate(end)}`
                : current.isTrial
                  ? `Se termine le ${formatDate(end)}`
                  : `Jusqu'au ${formatDate(end)}`}
            </p>
            {left !== null ? (
              <p className="flex items-center gap-2 rounded-lg border border-slate-200 bg-slate-50 px-3 py-1.5 text-slate-600">
                <Clock
                  className="size-4 text-[var(--tone-accent)]"
                  aria-hidden
                />
                {left === 0
                  ? 'Dernier jour'
                  : `${left} jour${left > 1 ? 's' : ''} restant${left > 1 ? 's' : ''}`}
              </p>
            ) : null}
          </div>
        ) : null}
      </div>

      {current.cancellationRequestedAt && end ? (
        <p className="mt-4 rounded-xl bg-amber-50 p-3 text-sm text-amber-900">
          Vous avez résilié votre abonnement : il reste actif jusqu'au{' '}
          {formatDate(end)}, puis la boutique passera en lecture seule.
        </p>
      ) : null}

      <hr className="my-6 border-slate-100" />
      <Usage state={state} />

      {canManage && (state.canRenew || state.canCancel) ? (
        <div className="mt-5 flex flex-wrap gap-2">
          {state.canRenew && !current.isTrial ? (
            <Button size="lg" onClick={onRenew}>
              Renouveler
            </Button>
          ) : null}
          {state.canCancel ? (
            <Button
              size="lg"
              variant="outline"
              className="text-destructive hover:text-destructive"
              onClick={onCancel}
            >
              Résilier
            </Button>
          ) : null}
        </div>
      ) : null}
    </Card>
  )
}

const dotTones: Record<StatusTone, string> = {
  info: 'border-[#C9D8FB] bg-[#EEF4FF] text-[#2B59C3] before:bg-[#2B59C3]',
  success: 'border-[#B7E4DB] bg-[#E8F7F4] text-[#00866F] before:bg-[#00866F]',
  warning: 'border-amber-200 bg-amber-50 text-amber-800 before:bg-amber-600',
  danger: 'border-[#F6C1BC] bg-[#FDECEA] text-[#C4261A] before:bg-[#C4261A]',
  neutral: 'border-slate-200 bg-slate-50 text-slate-600 before:bg-slate-400',
}

/** Rounded status label with a coloured dot ("● Essai"). */
function DotBadge({
  tone,
  children,
}: {
  tone: StatusTone
  children: ReactNode
}) {
  return (
    <span
      className={cn(
        'inline-flex items-center gap-2 rounded-full border px-3 py-1 text-sm font-semibold whitespace-nowrap',
        'before:size-1.5 before:shrink-0 before:rounded-full',
        dotTones[tone]
      )}
    >
      {children}
    </span>
  )
}

function Usage({ state }: { state: CurrentSubscription }) {
  const { usage } = state
  return (
    <dl className="mt-5 grid gap-4">
      <UsageBox
        icon={Package}
        label="Produits"
        used={usage.products}
        limit={usage.maxProducts}
      />
      <UsageBox
        icon={Users}
        label="Utilisateurs"
        used={usage.users}
        limit={usage.maxUsers}
      />
    </dl>
  )
}

function UsageBox({
  icon: Icon,
  label,
  used,
  limit,
}: {
  icon: LucideIcon
  label: string
  used: number
  limit: number | null
}) {
  const percent = limit ? Math.min(100, Math.round((used / limit) * 100)) : 0
  const full = limit !== null && used >= limit
  const available = limit === null ? null : Math.max(0, limit - used)

  return (
    <div className="rounded-2xl border border-slate-200 bg-slate-50/60 p-5">
      <dt className="flex items-center justify-between gap-3">
        <span className="flex items-center gap-3 font-semibold">
          <span className="flex size-9 items-center justify-center rounded-lg border border-slate-200 bg-white">
            <Icon className="size-4 text-[var(--tone-accent)]" aria-hidden />
          </span>
          {label}
        </span>
        <span className="text-sm text-slate-400">
          {limit === null ? 'Illimité' : `${percent}% utilisé`}
        </span>
      </dt>
      <dd className="mt-4">
        <div className="flex items-baseline justify-between gap-3">
          <p>
            <span className="text-2xl font-bold tabular-nums">
              {used.toLocaleString('fr-FR')}
            </span>
            {limit !== null ? (
              <span className="text-lg text-slate-400">
                {' '}
                / {limit.toLocaleString('fr-FR')}
              </span>
            ) : null}
          </p>
          {available !== null ? (
            <span
              className={cn(
                'text-sm font-medium',
                full ? 'text-[#C4261A]' : 'text-[var(--tone-accent)]'
              )}
            >
              {full
                ? 'Limite atteinte'
                : `${available.toLocaleString('fr-FR')} disponible${available > 1 ? 's' : ''}`}
            </span>
          ) : null}
        </div>
        {limit !== null ? (
          <div
            className="mt-4 h-2 overflow-hidden rounded-full bg-[var(--tone-track)]"
            role="progressbar"
            aria-label={`${label} utilisés`}
            aria-valuemin={0}
            aria-valuemax={limit}
            aria-valuenow={Math.min(used, limit)}
          >
            <div
              className={cn(
                'h-full rounded-full',
                full
                  ? 'bg-[#EF3826]'
                  : 'bg-gradient-to-r from-[var(--tone-accent)] to-[var(--tone-accent-to)]'
              )}
              style={{ width: `${percent}%` }}
            />
          </div>
        ) : null}
        {full ? (
          <p className="mt-2 text-xs text-[#C4261A]">
            Passez à une formule supérieure pour en ajouter.
          </p>
        ) : null}
      </dd>
    </div>
  )
}

function NextCard({ next }: { next: Subscription }) {
  return (
    <Card>
      <p className="text-muted-foreground text-sm">Prochaine période (payée)</p>
      <p className="mt-1 font-semibold">
        {subscriptionName(next)}
        {next.billingPeriod
          ? ` · ${billingPeriodLabels[next.billingPeriod]}`
          : ''}
      </p>
      {next.startsAt && next.endsAt ? (
        <p className="text-sm">
          Du {formatDate(next.startsAt)} au {formatDate(next.endsAt)}
        </p>
      ) : null}
    </Card>
  )
}

function PendingCard({
  request,
  canManage,
  onWithdraw,
}: {
  request: Subscription
  canManage: boolean
  onWithdraw: () => void
}) {
  return (
    <Card className="border-l-4 border-l-amber-400">
      <div className="flex items-start justify-between gap-4">
        <div className="min-w-0 space-y-1">
          <div className="flex flex-wrap items-center gap-2">
            <h2 className="text-lg font-semibold">Demande en attente</h2>
            <StatusPill tone="warning">En attente de paiement</StatusPill>
          </div>
          <p className="text-sm">
            Formule {request.planName}
            {request.billingPeriod
              ? ` · ${billingPeriodLabels[request.billingPeriod]}`
              : ''}
            {request.price !== null ? ` · ${formatPrice(request.price)}` : ''}
          </p>
          {request.requestedAt ? (
            <p className="text-muted-foreground text-sm">
              Demandée le {formatDate(request.requestedAt)}
            </p>
          ) : null}
        </div>
        {canManage ? (
          <Button
            variant="outline"
            size="sm"
            className="shrink-0"
            onClick={onWithdraw}
          >
            Annuler la demande
          </Button>
        ) : null}
      </div>
      <div className="mt-4 flex gap-3 rounded-xl bg-[#F5F6FA] p-4 text-sm">
        <CreditCard
          className="text-primary mt-0.5 size-5 shrink-0"
          aria-hidden
        />
        <p>
          Réglez{' '}
          <strong>
            {request.price !== null ? formatPrice(request.price) : 'le montant'}
          </strong>{' '}
          à l'équipe TuniShop (virement, espèces ou chèque). Votre formule sera
          activée dès la confirmation du paiement ; votre période en cours
          continue jusque-là.
        </p>
      </div>
    </Card>
  )
}

/**
 * Plan card looks, in the plans' order: light, bright gradient (recommended), dark. The colours are CSS variables
 * (index.css, "--plan-a/b/c-…") that follow the dashboard theme: blue by default, grey (D54).
 */
const planTiers = [
  { key: 'a', label: 'Idéal pour débuter' },
  { key: 'b', label: 'Recommandé' },
  { key: 'c', label: null },
] as const

function PlanCard({
  plan,
  index,
  period,
  current,
  disabled,
  onChoose,
}: {
  plan: Plan
  index: number
  period: BillingPeriod
  current: boolean
  disabled: boolean
  onChoose: () => void
}) {
  const tier = planTiers[Math.min(index, planTiers.length - 1)]
  const v = (name: string) => `var(--plan-${tier.key}-${name})`
  const label = current ? 'Formule actuelle' : tier.label
  return (
    <li
      data-plan-tier={tier.key}
      className={cn(
        'flex flex-col rounded-2xl border p-6 shadow-sm',
        tier.key === 'b' && 'shadow-xl shadow-slate-900/15 md:-translate-y-1'
      )}
      style={{
        backgroundImage: v('bg'),
        borderColor: v('border'),
        color: v('ink'),
      }}
    >
      <div className="flex items-center justify-between gap-2">
        <h3 className="text-xl font-semibold">{plan.name}</h3>
        {label ? (
          <span
            className="inline-flex items-center gap-1 rounded-full border px-2.5 py-1 text-xs font-semibold whitespace-nowrap"
            style={{
              backgroundColor: v('badge-bg'),
              color: v('badge-ink'),
              borderColor: v('badge-border'),
            }}
          >
            {current ? <Check className="size-3.5" aria-hidden /> : null}
            {label}
          </span>
        ) : null}
      </div>
      <p className="mt-4 text-3xl font-bold tracking-tight tabular-nums">
        {formatPrice(planPrice(plan, period))}
        <span
          className="ml-1 text-base font-normal"
          style={{ color: v('muted') }}
        >
          {period === 'Monthly' ? '/ mois' : '/ an'}
        </span>
      </p>
      <ul
        className="mt-5 flex-1 space-y-3 text-sm"
        style={{ color: v('muted') }}
      >
        <li className="flex items-center gap-2.5">
          <Check
            className="size-4 shrink-0"
            style={{ color: v('check') }}
            aria-hidden
          />
          {productLimitLabel(plan.maxProducts)}
        </li>
        <li className="flex items-center gap-2.5">
          <Check
            className="size-4 shrink-0"
            style={{ color: v('check') }}
            aria-hidden
          />
          {userLimitLabel(plan.maxUsers)}
        </li>
      </ul>
      <Button
        size="lg"
        className="mt-8 border font-semibold shadow-none hover:opacity-90"
        style={{
          backgroundColor: v('btn'),
          color: v('btn-ink'),
          borderColor: v('btn-border'),
        }}
        disabled={disabled}
        onClick={onChoose}
        aria-label={`Choisir la formule ${plan.name}`}
      >
        {current ? 'Reprendre cette formule' : 'Choisir'}
      </Button>
    </li>
  )
}

function PeriodSwitch({
  value,
  onChange,
}: {
  value: BillingPeriod
  onChange: (value: BillingPeriod) => void
}) {
  return (
    <div
      role="radiogroup"
      aria-label="Période de facturation"
      className="bg-muted inline-flex rounded-full p-1"
    >
      {(['Monthly', 'Yearly'] as const).map((option) => (
        <button
          key={option}
          type="button"
          role="radio"
          aria-checked={value === option}
          onClick={() => onChange(option)}
          className={cn(
            'focus-visible:ring-ring/50 rounded-full px-4 py-1.5 text-sm font-medium outline-none focus-visible:ring-3',
            value === option
              ? 'bg-white shadow-sm'
              : 'text-muted-foreground hover:text-foreground'
          )}
        >
          {billingPeriodLabels[option]}
        </button>
      ))}
    </div>
  )
}

function HistoryCard({ className }: { className?: string }) {
  const history = useSubscriptionHistory()
  return (
    <Card className={className}>
      <h2 className="mb-4 text-lg font-semibold">Historique</h2>
      {history.isPending ? (
        <Loading>Chargement de l'historique…</Loading>
      ) : history.isError ? (
        <FormAlert>{history.error.message}</FormAlert>
      ) : (
        <div className="overflow-x-auto">
          <table className="w-full text-sm">
            <caption className="sr-only">Historique de l'abonnement</caption>
            <thead className="text-muted-foreground text-left">
              <tr className="border-b">
                <th scope="col" className="py-2 pr-4 font-medium">
                  Formule
                </th>
                <th scope="col" className="py-2 pr-4 font-medium">
                  Statut
                </th>
                <th scope="col" className="py-2 pr-4 font-medium">
                  Période
                </th>
                <th
                  scope="col"
                  className="py-2 pr-4 text-right font-medium whitespace-nowrap"
                >
                  Montant payé
                </th>
              </tr>
            </thead>
            <tbody>
              {history.data.map((row) => {
                const status = subscriptionStatus(row)
                const start = row.startsAt
                const end = periodEnd(row)
                return (
                  <tr key={row.id} className="border-b last:border-0">
                    <td className="py-3 pr-4 font-medium">
                      {subscriptionName(row)}
                      {row.billingPeriod
                        ? ` · ${billingPeriodLabels[row.billingPeriod]}`
                        : ''}
                    </td>
                    <td className="py-3 pr-4">
                      <StatusPill tone={status.tone}>{status.label}</StatusPill>
                    </td>
                    <td className="text-muted-foreground py-3 pr-4">
                      {start && end
                        ? `Du ${formatDate(start)} au ${formatDate(end)}`
                        : row.requestedAt
                          ? `Demandée le ${formatDate(row.requestedAt)}`
                          : '—'}
                    </td>
                    <td className="py-3 pr-4 text-right tabular-nums">
                      {row.amountPaid !== null
                        ? formatPrice(row.amountPaid)
                        : '—'}
                    </td>
                  </tr>
                )
              })}
            </tbody>
          </table>
        </div>
      )}
    </Card>
  )
}

function confirmTitle(action: PendingAction) {
  switch (action.kind) {
    case 'request':
      return `Demander la formule ${action.plan.name} ?`
    case 'renew':
      return 'Renouveler votre formule ?'
    case 'cancel':
      return 'Résilier votre abonnement ?'
    case 'withdraw':
      return 'Annuler votre demande ?'
  }
}

function confirmText(
  action: PendingAction,
  state: CurrentSubscription
): ReactNode {
  const end = state.current ? periodEnd(state.current) : null
  switch (action.kind) {
    case 'request':
      return `${billingPeriodLabels[action.period]} · ${formatPrice(planPrice(action.plan, action.period))}. Le paiement se fait hors ligne auprès de l'équipe TuniShop ; la formule sera activée dès sa confirmation.`
    case 'renew':
      return 'Une nouvelle période de votre dernière formule sera demandée. Elle commencera à la fin de la période en cours, dès la confirmation de votre paiement.'
    case 'cancel':
      return `Votre abonnement restera actif${end ? ` jusqu'au ${formatDate(end)}` : ''}, puis la boutique passera en lecture seule et sera fermée au public. Cette action est définitive.`
    case 'withdraw':
      return "La demande sera supprimée. Votre période en cours n'est pas modifiée."
  }
}

function confirmLabel(action: PendingAction) {
  switch (action.kind) {
    case 'request':
      return 'Envoyer la demande'
    case 'renew':
      return 'Renouveler'
    case 'cancel':
      return 'Résilier'
    case 'withdraw':
      return 'Annuler la demande'
  }
}

function Card({
  children,
  className,
}: {
  children: ReactNode
  className?: string
}) {
  return (
    <div
      className={cn(
        'rounded-2xl border border-slate-200/80 bg-white p-5 shadow-sm md:p-8',
        className
      )}
    >
      {children}
    </div>
  )
}

function Loading({ children }: { children: ReactNode }) {
  return (
    <p
      role="status"
      className="text-muted-foreground flex items-center justify-center gap-2 py-10 text-sm"
    >
      <Loader2 className="size-4 animate-spin" aria-hidden />
      {children}
    </p>
  )
}

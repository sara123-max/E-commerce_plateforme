import { useEffect, useState } from 'react'
import { Link } from 'react-router'
import {
  Loader2,
  MailPlus,
  RotateCcw,
  Send,
  UserCheck,
  UserMinus,
  UserPlus,
  UserX,
  UsersRound,
  X,
} from 'lucide-react'
import { toast } from 'sonner'
import { Button } from '@/components/ui/button'
import { ConfirmDialog } from '@/components/shared/ConfirmDialog'
import { FormAlert } from '@/components/shared/FormAlert'
import { PageHeader } from '@/components/shared/PageHeader'
import { StatusPill } from '@/components/shared/StatusPill'
import { roleLabels } from '@/features/auth/api/types'
import { useSession } from '@/features/auth/session/use-session'
import { formatDate } from '@/features/orders/order-labels'
import { cn } from '@/lib/utils'
import { InviteDialog } from './InviteDialog'
import {
  invitableRoles,
  invitationStatusLabels,
  invitationStatusTones,
  memberStatusLabels,
  memberStatusTones,
} from './team-labels'
import {
  MAX_INVITATION_SENDS,
  useTeam,
  useTeamMutations,
  type TeamInvitation,
  type TeamMember,
  type Team,
} from './team-api'

/** The current time, refreshed every 15 s (enables "Renvoyer" once the 1-minute wait is over). */
function useNow(intervalMs = 15_000) {
  const [now, setNow] = useState(() => Date.now())
  useEffect(() => {
    const timer = window.setInterval(() => setNow(Date.now()), intervalMs)
    return () => window.clearInterval(timer)
  }, [intervalMs])
  return now
}

type Pending =
  | { kind: 'disable' | 'enable' | 'remove'; member: TeamMember }
  | { kind: 'revoke'; invitation: TeamInvitation }

/**
 * The shop's team (US-010…012, D52, D53): seats of the plan, members and invitations waiting for an answer.
 * Every action is checked again by the server (Owner protected, Administrator limited, nobody on themselves).
 */
export function TeamPage() {
  const session = useSession()
  const team = useTeam()
  const actions = useTeamMutations()
  const [inviting, setInviting] = useState(false)
  const [pending, setPending] = useState<Pending | null>(null)
  const now = useNow()

  const actorRole =
    session.status === 'authenticated'
      ? (session.session.store?.role ?? null)
      : null
  const roles = invitableRoles(actorRole)
  const full = team.data?.seats.available === 0

  async function run<T>(
    action: () => Promise<T>,
    success: string
  ): Promise<void> {
    try {
      await action()
      toast.success(success)
    } catch (error) {
      toast.error(error instanceof Error ? error.message : 'Action impossible.')
    }
  }

  async function confirm() {
    if (!pending) return
    if (pending.kind === 'revoke') {
      await run(
        () => actions.revoke.mutateAsync(pending.invitation.id),
        `Invitation de ${pending.invitation.contact} annulée.`
      )
    } else {
      const { member } = pending
      const name =
        member.fullName || member.email || member.phone || 'Ce membre'
      if (pending.kind === 'disable') {
        await run(
          () => actions.disable.mutateAsync(member.userId),
          `${name} n'a plus accès à la boutique.`
        )
      } else if (pending.kind === 'enable') {
        await run(
          () => actions.enable.mutateAsync(member.userId),
          `${name} a de nouveau accès à la boutique.`
        )
      } else {
        await run(
          () => actions.remove.mutateAsync(member.userId),
          `${name} a été retiré(e) de l'équipe.`
        )
      }
    }
    setPending(null)
  }

  const confirming =
    actions.revoke.isPending ||
    actions.disable.isPending ||
    actions.enable.isPending ||
    actions.remove.isPending

  return (
    <>
      <PageHeader
        title="Équipe"
        description="Les personnes qui gèrent la boutique avec vous, et les invitations envoyées."
        actions={
          roles.length > 0 ? (
            <Button
              size="lg"
              onClick={() => setInviting(true)}
              disabled={!team.data || full}
              title={
                full
                  ? 'Toutes les places de votre offre sont utilisées.'
                  : undefined
              }
            >
              <UserPlus className="size-4" aria-hidden />
              Inviter un membre
            </Button>
          ) : null
        }
      />

      {team.isPending ? (
        <p
          role="status"
          className="text-muted-foreground flex items-center gap-2 py-10 text-sm"
        >
          <Loader2 className="size-4 animate-spin" aria-hidden />
          Chargement de l'équipe…
        </p>
      ) : team.isError ? (
        <FormAlert>{team.error.message}</FormAlert>
      ) : (
        // Members and invitations on the left, the seats card on the right
        // (on small screens the seats card comes first).
        <div className="grid items-start gap-6 xl:grid-cols-[minmax(0,1fr)_20rem]">
          <SeatsCard
            team={team.data}
            className="xl:sticky xl:top-24 xl:order-last"
          />

          <div className="min-w-0 space-y-6">
            <section
              aria-label="Membres"
              className="rounded-2xl border border-slate-200/80 bg-white shadow-sm"
            >
              <h2 className="border-b px-5 py-4 text-base font-bold">
                Membres ({team.data.members.length})
              </h2>
              <ul className="divide-y">
                {team.data.members.map((member) => (
                  <MemberRow
                    key={member.userId}
                    member={member}
                    onAction={(kind) => setPending({ kind, member })}
                  />
                ))}
              </ul>
            </section>

            <section
              aria-label="Invitations en attente"
              className="rounded-2xl border border-slate-200/80 bg-white shadow-sm"
            >
              <h2 className="border-b px-5 py-4 text-base font-bold">
                Invitations en attente ({team.data.invitations.length})
              </h2>
              {team.data.invitations.length === 0 ? (
                <div className="flex flex-col items-center gap-2 px-5 py-10 text-center text-sm text-slate-500">
                  <span className="flex size-12 items-center justify-center rounded-2xl bg-[var(--dash-soft)] text-[var(--dash-soft-ink)]">
                    <MailPlus className="size-6" aria-hidden />
                  </span>
                  Aucune invitation en attente.
                </div>
              ) : (
                <ul className="divide-y">
                  {team.data.invitations.map((invitation) => (
                    <InvitationRow
                      key={invitation.id}
                      invitation={invitation}
                      now={now}
                      resending={
                        actions.resend.isPending &&
                        actions.resend.variables === invitation.id
                      }
                      onResend={() =>
                        run(
                          () => actions.resend.mutateAsync(invitation.id),
                          `Nouveau lien envoyé à ${invitation.contact}.`
                        )
                      }
                      onRevoke={() =>
                        setPending({ kind: 'revoke', invitation })
                      }
                    />
                  ))}
                </ul>
              )}
            </section>
          </div>
        </div>
      )}

      {inviting ? (
        <InviteDialog
          roles={roles}
          open={inviting}
          onOpenChange={setInviting}
        />
      ) : null}

      <ConfirmDialog
        open={pending !== null}
        onOpenChange={(open) => !open && setPending(null)}
        pending={confirming}
        destructive={pending?.kind !== 'enable'}
        onConfirm={confirm}
        {...confirmText(pending)}
      />
    </>
  )
}

function confirmText(pending: Pending | null) {
  if (!pending) return { title: '', description: '', confirmLabel: '' }
  if (pending.kind === 'revoke') {
    return {
      title: "Annuler l'invitation ?",
      description: `Le lien envoyé à ${pending.invitation.contact} ne fonctionnera plus, et la place sera libérée.`,
      confirmLabel: "Annuler l'invitation",
    }
  }
  const name = pending.member.fullName || 'ce membre'
  switch (pending.kind) {
    case 'disable':
      return {
        title: `Désactiver ${name} ?`,
        description:
          "Son accès à la boutique est coupé immédiatement. Son compte est conservé et vous pourrez le réactiver s'il reste une place.",
        confirmLabel: 'Désactiver',
      }
    case 'enable':
      return {
        title: `Réactiver ${name} ?`,
        description:
          'Il ou elle retrouve son accès avec le même rôle. Cela utilise une place de votre offre.',
        confirmLabel: 'Réactiver',
      }
    case 'remove':
      return {
        title: `Retirer ${name} de l'équipe ?`,
        description:
          "Son accès à cette boutique est supprimé. Son compte TuniShop n'est pas supprimé (il peut appartenir à d'autres boutiques).",
        confirmLabel: "Retirer de l'équipe",
      }
  }
}

/** The seats of the plan, and what uses them (D53). The total always comes
 *  from the server; the breakdown is counted from the lists shown. */
function SeatsCard({ team, className }: { team: Team; className?: string }) {
  const { seats } = team
  const owner = team.members.filter((m) => m.role === 'Owner').length
  const members = team.members.filter(
    (m) => m.role !== 'Owner' && m.status !== 'Disabled'
  ).length
  const invitations = team.invitations.filter(
    (i) => i.status === 'Pending'
  ).length
  const full = seats.available === 0
  // Unlimited: the bar only shows how the used seats are split.
  const scale = Math.max(seats.max ?? seats.used, 1)
  const parts = [owner, members, invitations].filter((count) => count > 0)
  const rows: [string, number][] = [
    ['Propriétaire', owner],
    ['Membres actifs', members],
    ['Invitations en attente', invitations],
  ]

  return (
    <section
      aria-label="Places de l'offre"
      className={cn(
        'rounded-2xl border border-slate-200/80 bg-white p-5 shadow-sm',
        className
      )}
    >
      <div className="flex items-center gap-3">
        <span className="flex size-10 items-center justify-center rounded-full bg-[var(--dash-soft)] text-[var(--dash-soft-ink)]">
          <UsersRound className="size-5" aria-hidden />
        </span>
        <h2 className="font-semibold">Places utilisées</h2>
      </div>
      <p className="text-muted-foreground mt-3 text-xs leading-relaxed">
        Le propriétaire, les membres actifs et les invitations en attente
        comptent.
      </p>

      <div className="mt-5 flex items-end justify-between gap-3">
        <p className="text-4xl font-bold tabular-nums">
          {seats.used}
          <span className="ml-1 text-base font-normal text-slate-500">
            {seats.max === null ? '· illimité' : `/ ${seats.max}`}
          </span>
        </p>
        <span
          className={cn(
            'mb-1 rounded-md border px-2 py-0.5 text-[11px] font-medium',
            full
              ? 'border-[#F5C2BD] bg-[#FDECEA] text-[#C4261A]'
              : 'border-slate-200 bg-white text-slate-600'
          )}
        >
          {seats.available === null
            ? 'illimité'
            : full
              ? 'Complet'
              : `${seats.available} place${seats.available > 1 ? 's' : ''} disponible${seats.available > 1 ? 's' : ''}`}
        </span>
      </div>

      <div
        className="mt-3 flex h-2 gap-0.5 overflow-hidden rounded-full bg-[var(--tone-track)]"
        role="progressbar"
        aria-label="Places utilisées"
        aria-valuemin={0}
        aria-valuemax={seats.max ?? seats.used}
        aria-valuenow={
          seats.max === null ? seats.used : Math.min(seats.used, seats.max)
        }
      >
        {parts.map((count, index) => (
          <div
            key={index}
            className={cn(
              'h-full',
              full ? 'bg-[#EF3826]' : 'bg-[var(--tone-accent)]'
            )}
            style={{ width: `${(count / scale) * 100}%` }}
          />
        ))}
      </div>

      <dl className="mt-5 space-y-2.5 text-sm">
        {rows.map(([label, count]) => (
          <div key={label} className="flex justify-between gap-3">
            <dt className="text-slate-600">{label}</dt>
            <dd className="font-medium tabular-nums">{count}</dd>
          </div>
        ))}
        <div className="flex justify-between gap-3 border-t pt-3">
          <dt className="text-slate-600">Total utilisé</dt>
          <dd className="font-semibold tabular-nums">
            {seats.used} place{seats.used > 1 ? 's' : ''}
          </dd>
        </div>
      </dl>

      {full ? (
        <p className="mt-4 text-sm text-[#C4261A]">
          Toutes les places sont utilisées.{' '}
          <Link to="/dashboard/subscription" className="font-medium underline">
            Passer à une offre supérieure
          </Link>{' '}
          ou annulez une invitation pour en libérer une.
        </p>
      ) : null}
    </section>
  )
}

function MemberRow({
  member,
  onAction,
}: {
  member: TeamMember
  onAction: (kind: 'disable' | 'enable' | 'remove') => void
}) {
  const contact = member.email ?? member.phone ?? ''
  return (
    <li className="flex flex-wrap items-center gap-x-4 gap-y-2 px-5 py-4">
      <span
        aria-hidden
        className="flex size-10 shrink-0 items-center justify-center rounded-full bg-[var(--dash-soft)] text-sm font-semibold text-[var(--dash-soft-ink)]"
      >
        {initials(member.fullName || contact)}
      </span>
      <div className="min-w-0 flex-1">
        <p className="flex items-center gap-2 truncate font-semibold">
          {member.fullName || contact}
          {member.isCurrentUser ? (
            <span className="rounded bg-slate-100 px-1.5 py-0.5 text-[10px] font-semibold text-slate-600">
              Vous
            </span>
          ) : null}
        </p>
        <p className="text-muted-foreground text-xs break-words">
          {contact}
          {member.joinedAt
            ? ` · membre depuis le ${formatDate(member.joinedAt)}`
            : ''}
        </p>
      </div>
      <span className="text-sm font-medium whitespace-nowrap text-slate-700 sm:min-w-36 sm:text-right">
        {roleLabels[member.role]}
      </span>
      <span className="flex sm:w-24 sm:justify-center">
        <StatusPill tone={memberStatusTones[member.status]}>
          {memberStatusLabels[member.status]}
        </StatusPill>
      </span>
      <div className="flex min-w-48 justify-end gap-2">
        {member.canManage ? (
          <>
            {member.status === 'Disabled' ? (
              <Button
                variant="outline"
                size="sm"
                onClick={() => onAction('enable')}
              >
                <UserCheck aria-hidden />
                Réactiver
              </Button>
            ) : (
              <Button
                variant="outline"
                size="sm"
                onClick={() => onAction('disable')}
              >
                <UserX aria-hidden />
                Désactiver
              </Button>
            )}
            <Button
              variant="destructive"
              size="sm"
              onClick={() => onAction('remove')}
              aria-label={`Retirer ${member.fullName || contact} de l'équipe`}
            >
              <UserMinus aria-hidden />
              Retirer
            </Button>
          </>
        ) : null}
      </div>
    </li>
  )
}

function InvitationRow({
  invitation,
  now,
  resending,
  onResend,
  onRevoke,
}: {
  invitation: TeamInvitation
  now: number
  resending: boolean
  onResend: () => void
  onRevoke: () => void
}) {
  const expired = invitation.status === 'Expired'
  const maxed = invitation.sendCount >= MAX_INVITATION_SENDS
  const tooSoon = new Date(invitation.resendAvailableAt).getTime() > now
  return (
    <li className="flex flex-wrap items-center gap-x-4 gap-y-2 px-5 py-4">
      <span
        aria-hidden
        className="flex size-10 shrink-0 items-center justify-center rounded-full border border-dashed border-slate-300 text-slate-400"
      >
        <Send className="size-4" />
      </span>
      <div className="min-w-0 flex-1">
        <p className="truncate font-semibold">{invitation.contact}</p>
        <p className="text-muted-foreground text-xs">
          {invitation.channel === 'Email' ? 'Par e-mail' : 'Par SMS'} ·{' '}
          {expired
            ? `expirée le ${formatDate(invitation.expiresAt)}`
            : `expire le ${formatDate(invitation.expiresAt)}`}{' '}
          · envoyée {invitation.sendCount} fois
        </p>
      </div>
      <span className="text-sm font-medium whitespace-nowrap text-slate-700 sm:min-w-36 sm:text-right">
        {roleLabels[invitation.role]}
      </span>
      <span className="flex sm:w-24 sm:justify-center">
        <StatusPill tone={invitationStatusTones[invitation.status]}>
          {invitationStatusLabels[invitation.status]}
        </StatusPill>
      </span>
      <div className="flex min-w-48 justify-end gap-2">
        {invitation.canManage ? (
          <>
            <Button
              variant="outline"
              size="sm"
              onClick={onResend}
              disabled={resending || maxed || tooSoon}
              title={
                maxed
                  ? `Déjà envoyée ${MAX_INVITATION_SENDS} fois : annulez-la puis invitez à nouveau.`
                  : tooSoon
                    ? "Patientez une minute avant de renvoyer l'invitation."
                    : 'Envoie un nouveau lien, valable 7 jours (le précédent ne fonctionne plus).'
              }
            >
              {resending ? (
                <Loader2 className="animate-spin" aria-hidden />
              ) : (
                <RotateCcw aria-hidden />
              )}
              Renvoyer
            </Button>
            <Button
              variant="destructive"
              size="sm"
              onClick={onRevoke}
              aria-label={`Annuler l'invitation de ${invitation.contact}`}
            >
              <X aria-hidden />
              Annuler
            </Button>
          </>
        ) : null}
      </div>
    </li>
  )
}

function initials(name: string) {
  const parts = name.trim().split(/\s+/).filter(Boolean)
  const letters =
    parts.length > 1
      ? parts[0][0] + parts[parts.length - 1][0]
      : parts[0]?.slice(0, 2)
  return (letters ?? '?').toUpperCase()
}

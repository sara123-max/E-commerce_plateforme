import { useEffect, useMemo, useState } from 'react'
import { useForm } from 'react-hook-form'
import { zodResolver } from '@hookform/resolvers/zod'
import { useMutation, useQuery } from '@tanstack/react-query'
import { Link, useLocation, useNavigate } from 'react-router'
import { Loader2, Store } from 'lucide-react'
import { toast } from 'sonner'
import { z } from 'zod'
import { TextField } from '@/components/shared/TextField'
import { PasswordField } from '@/components/shared/PasswordField'
import { FormAlert } from '@/components/shared/FormAlert'
import { SubmitButton } from '@/components/shared/SubmitButton'
import { applyServerErrors } from '@/lib/form-errors'
import { teamApi, type InvitationPreview } from '@/features/team/team-api'
import { formatDate } from '@/features/orders/order-labels'
import { roleLabels } from '../api/types'
import { startSession } from '../session/session'
import { AuthCard } from '../components/AuthCard'
import { newPasswordSchema, PASSWORD_HINT } from '../schemas'

type InvitationForm = {
  fullName: string
  password: string
  confirmPassword: string
}

/** Existing account: its password only. New account: name + a strong password typed twice. */
function schemaFor(hasAccount: boolean) {
  return z
    .object({
      fullName: z.string(),
      password: z.string(),
      confirmPassword: z.string(),
    })
    .superRefine((v, ctx) => {
      if (hasAccount) {
        if (!v.password) {
          ctx.addIssue({
            code: 'custom',
            path: ['password'],
            message: 'Le mot de passe est obligatoire.',
          })
        }
        return
      }
      const name = v.fullName.trim()
      if (!name) {
        ctx.addIssue({
          code: 'custom',
          path: ['fullName'],
          message: 'Le nom complet est obligatoire.',
        })
      } else if (name.length > 150) {
        ctx.addIssue({
          code: 'custom',
          path: ['fullName'],
          message: 'Le nom complet est trop long (150 caractères maximum).',
        })
      }
      const strong = newPasswordSchema.safeParse(v.password)
      if (!strong.success) {
        ctx.addIssue({
          code: 'custom',
          path: ['password'],
          message: strong.error.issues[0].message,
        })
      }
      if (!v.confirmPassword) {
        ctx.addIssue({
          code: 'custom',
          path: ['confirmPassword'],
          message: 'Confirmez le mot de passe.',
        })
      } else if (v.password !== v.confirmPassword) {
        ctx.addIssue({
          code: 'custom',
          path: ['confirmPassword'],
          message: 'Les mots de passe ne correspondent pas.',
        })
      }
    })
}

/** The token is in the link's fragment ("…/invitation#token=…"): it never reaches a server log. */
function tokenFromHash(hash: string) {
  return new URLSearchParams(hash.replace(/^#/, '')).get('token') ?? ''
}

/**
 * Page opened from an invitation link (US-012, D52). Shows the shop, the role chosen by the inviter and the
 * (masked) contact, then joins the team: with the password of the existing account, or by creating an account.
 * The calls are sent WITHOUT the current session, so a person signed in to another shop can still accept.
 */
export function AcceptInvitationPage() {
  const location = useLocation()
  const navigate = useNavigate()
  const [token] = useState(() => tokenFromHash(location.hash))

  // Removes the token from the address bar (history, screenshots…) once read.
  useEffect(() => {
    if (location.hash) navigate('/invitation', { replace: true })
  }, [location.hash, navigate])

  const preview = useQuery({
    queryKey: ['invitation', token],
    queryFn: () => teamApi.lookup(token),
    enabled: token.length > 0,
    retry: false,
    staleTime: Infinity,
  })

  if (!token || preview.isError) {
    return (
      <AuthCard
        eyebrow="Invitation"
        title="Lien d'invitation invalide"
        footer={
          <Link
            to="/login"
            className="text-primary font-medium hover:underline"
          >
            Aller à la connexion
          </Link>
        }
      >
        <FormAlert>
          {preview.error?.message ??
            "Ce lien d'invitation n'est plus valide. Demandez une nouvelle invitation à la boutique."}
        </FormAlert>
      </AuthCard>
    )
  }

  if (preview.isPending) {
    return (
      <AuthCard eyebrow="Invitation" hiddenTitle="Invitation">
        <p
          role="status"
          className="text-muted-foreground flex items-center gap-2 text-sm"
        >
          <Loader2 className="size-4 animate-spin" aria-hidden />
          Vérification du lien…
        </p>
      </AuthCard>
    )
  }

  return <AcceptForm token={token} invitation={preview.data} />
}

function AcceptForm({
  token,
  invitation,
}: {
  token: string
  invitation: InvitationPreview
}) {
  const navigate = useNavigate()
  const [formError, setFormError] = useState<string | null>(null)
  const schema = useMemo(
    () => schemaFor(invitation.hasAccount),
    [invitation.hasAccount]
  )
  const {
    register,
    handleSubmit,
    setError,
    formState: { errors },
  } = useForm<InvitationForm>({
    resolver: zodResolver(schema),
    defaultValues: { fullName: '', password: '', confirmPassword: '' },
  })

  const accept = useMutation({
    mutationFn: (values: InvitationForm) =>
      teamApi.accept({
        token,
        fullName: invitation.hasAccount ? null : values.fullName.trim(),
        password: values.password,
      }),
    onSuccess: (session) => {
      startSession(session)
      toast.success(`Bienvenue dans l'équipe de ${invitation.storeName} !`)
      navigate('/dashboard', { replace: true })
    },
    onError: (error) => {
      setFormError(applyServerErrors(error, setError, ['fullName', 'password']))
    },
  })

  return (
    <AuthCard
      eyebrow="Invitation"
      title={`Rejoindre ${invitation.storeName}`}
      description={
        invitation.hasAccount
          ? 'Un compte TuniShop utilise déjà ce contact : entrez son mot de passe pour rejoindre la boutique.'
          : 'Créez votre compte pour rejoindre la boutique.'
      }
      footer={
        invitation.hasAccount ? (
          <Link
            to="/forgot-password"
            className="text-primary font-medium hover:underline"
          >
            Mot de passe oublié ?
          </Link>
        ) : null
      }
    >
      <div className="mb-5 flex items-center gap-3 rounded-xl border border-slate-200 bg-slate-50 p-3 text-sm">
        <span className="bg-primary/10 text-primary flex size-10 shrink-0 items-center justify-center rounded-lg">
          <Store className="size-5" aria-hidden />
        </span>
        <dl className="min-w-0 leading-tight">
          <dt className="sr-only">Rôle</dt>
          <dd className="font-semibold">{roleLabels[invitation.role]}</dd>
          <dt className="sr-only">Invitation pour</dt>
          <dd className="text-muted-foreground truncate text-xs">
            Pour {invitation.contact} · valable jusqu'au{' '}
            {formatDate(invitation.expiresAt)}
          </dd>
        </dl>
      </div>

      <form
        onSubmit={handleSubmit((values) => {
          setFormError(null)
          accept.mutate(values)
        })}
        noValidate
        className="space-y-4"
      >
        {formError ? <FormAlert>{formError}</FormAlert> : null}
        {invitation.hasAccount ? (
          <PasswordField
            label="Mot de passe"
            autoComplete="current-password"
            className="h-10"
            error={errors.password?.message}
            {...register('password')}
          />
        ) : (
          <>
            <TextField
              label="Nom complet"
              autoComplete="name"
              className="h-10"
              error={errors.fullName?.message}
              {...register('fullName')}
            />
            <PasswordField
              label="Mot de passe"
              autoComplete="new-password"
              className="h-10"
              hint={PASSWORD_HINT}
              error={errors.password?.message}
              {...register('password')}
            />
            <PasswordField
              label="Confirmer le mot de passe"
              autoComplete="new-password"
              className="h-10"
              error={errors.confirmPassword?.message}
              {...register('confirmPassword')}
            />
          </>
        )}
        <SubmitButton loading={accept.isPending} loadingText="Connexion…">
          Rejoindre la boutique
        </SubmitButton>
      </form>
    </AuthCard>
  )
}

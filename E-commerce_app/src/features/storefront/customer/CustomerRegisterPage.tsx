import { useState } from 'react'
import { Controller, useForm } from 'react-hook-form'
import { zodResolver } from '@hookform/resolvers/zod'
import { useMutation, useQueryClient } from '@tanstack/react-query'
import { Link, useLocation } from 'react-router'
import { toast } from 'sonner'
import { z } from 'zod'
import { Button } from '@/components/ui/button'
import { CodeInput } from '@/components/shared/CodeInput'
import { FormAlert } from '@/components/shared/FormAlert'
import { PasswordField } from '@/components/shared/PasswordField'
import { SubmitButton } from '@/components/shared/SubmitButton'
import { TextField } from '@/components/shared/TextField'
import { formatSeconds, useCountdown } from '@/hooks/use-countdown'
import { ApiError } from '@/lib/api-client'
import { applyServerErrors } from '@/lib/form-errors'
import {
  identifierSchema,
  looksLikeEmail,
  newPasswordSchema,
  PASSWORD_HINT,
} from '@/features/auth/schemas'
import { moveBrowserCartToAccount } from '../cart/use-cart'
import { customerApi, type CustomerSignUpStarted } from './customer-api'
import { startCustomerSession } from './customer-session'
import { CustomerAuthCard, shopButton } from './CustomerAuthCard'
import type { CustomerLoginState } from './guards'

const accountSchema = z
  .object({
    fullName: z
      .string()
      .trim()
      .min(1, 'Le nom complet est obligatoire.')
      .max(150, 'Le nom est trop long.'),
    contact: identifierSchema,
    password: newPasswordSchema,
    confirmPassword: z.string(),
  })
  .refine((v) => v.password === v.confirmPassword, {
    path: ['confirmPassword'],
    message: 'Les mots de passe ne correspondent pas.',
  })
type AccountForm = z.infer<typeof accountSchema>

const codeSchema = z.object({
  code: z.string().regex(/^[0-9]{6}$/, 'Saisissez les 6 chiffres du code.'),
})
type CodeForm = z.infer<typeof codeSchema>

/** The server names the field "email" or "phone"; the form has one "contact" field for both. */
function asContactErrors(error: unknown): unknown {
  if (!(error instanceof ApiError) || !error.problem?.errors) return error
  const {
    email = [],
    phone = [],
    contact = [],
    ...others
  } = error.problem.errors
  const merged = [...email, ...phone, ...contact]
  return new ApiError(error.status, error.message, {
    ...error.problem,
    errors: merged.length > 0 ? { ...others, contact: merged } : others,
  })
}

/** The server gives the date; the client clock may differ, so the wait never exceeds 60 s. */
function resendTarget(resendAvailableAt: string) {
  const wait = Date.parse(resendAvailableAt) - Date.now()
  return Date.now() + Math.min(Math.max(wait, 0), 60_000)
}

/**
 * Customer sign-up on this shop (US-074): 1) name, email OR phone, password; 2) the 6-digit code sent by
 * email or SMS. The account is created and the customer signed in when the code is right.
 */
export function CustomerRegisterPage() {
  const [started, setStarted] = useState<CustomerSignUpStarted | null>(null)
  const redirect = useLocation().state as CustomerLoginState | null

  return started ? (
    <VerifyStep started={started} onRestart={() => setStarted(null)} />
  ) : (
    <AccountStep onStarted={setStarted} redirect={redirect} />
  )
}

function AccountStep({
  onStarted,
  redirect,
}: {
  onStarted: (started: CustomerSignUpStarted) => void
  redirect: CustomerLoginState | null
}) {
  const [formError, setFormError] = useState<string | null>(null)
  const {
    register,
    handleSubmit,
    setError,
    formState: { errors },
  } = useForm<AccountForm>({
    resolver: zodResolver(accountSchema),
    defaultValues: {
      fullName: '',
      contact: '',
      password: '',
      confirmPassword: '',
    },
  })

  const start = useMutation({
    mutationFn: (v: AccountForm) =>
      customerApi.register({
        fullName: v.fullName,
        ...(looksLikeEmail(v.contact)
          ? { email: v.contact }
          : { phone: v.contact }),
        password: v.password,
        confirmPassword: v.confirmPassword,
      }),
    onSuccess: onStarted,
    onError: (error) => {
      const message = applyServerErrors(asContactErrors(error), setError, [
        'fullName',
        'password',
        'confirmPassword',
        'contact',
      ])
      setFormError(message)
    },
  })

  return (
    <CustomerAuthCard
      title="Créer un compte"
      intro="Un compte suffit pour commander et suivre vos commandes."
      footer={
        <>
          Déjà un compte ?{' '}
          <Link
            to="/login"
            state={redirect}
            className="font-medium text-black underline"
          >
            Se connecter
          </Link>
        </>
      }
    >
      <form
        onSubmit={handleSubmit((values) => {
          setFormError(null)
          start.mutate(values)
        })}
        noValidate
        className="space-y-4"
      >
        {formError ? <FormAlert>{formError}</FormAlert> : null}
        <TextField
          label="Nom complet"
          autoComplete="name"
          className="h-10"
          error={errors.fullName?.message}
          {...register('fullName')}
        />
        <TextField
          label="E-mail ou téléphone"
          autoComplete="username"
          placeholder="nom@exemple.com ou 98 123 456"
          hint="Nous vous y enverrons un code de vérification."
          className="h-10"
          error={errors.contact?.message}
          {...register('contact')}
        />
        <PasswordField
          label="Mot de passe"
          autoComplete="new-password"
          hint={PASSWORD_HINT}
          className="h-10"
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
        <SubmitButton
          loading={start.isPending}
          loadingText="Envoi du code…"
          className={shopButton}
        >
          Recevoir mon code
        </SubmitButton>
      </form>
    </CustomerAuthCard>
  )
}

function VerifyStep({
  started,
  onRestart,
}: {
  started: CustomerSignUpStarted
  onRestart: () => void
}) {
  const queryClient = useQueryClient()
  const [formError, setFormError] = useState<string | null>(null)
  const [resendAt, setResendAt] = useState(() =>
    resendTarget(started.resendAvailableAt)
  )
  const secondsLeft = useCountdown(resendAt)

  const {
    control,
    handleSubmit,
    setError,
    setValue,
    formState: { errors },
  } = useForm<CodeForm>({
    resolver: zodResolver(codeSchema),
    defaultValues: { code: '' },
  })

  const verify = useMutation({
    mutationFn: (v: CodeForm) =>
      customerApi.verify(started.registrationId, v.code),
    onSuccess: async (session) => {
      startCustomerSession(session)
      await moveBrowserCartToAccount(queryClient)
      toast.success(
        `Bienvenue, ${session.customer.fullName} ! Votre compte est créé.`
      )
    },
    onError: (error) => {
      setFormError(applyServerErrors(error, setError, ['code']))
      setValue('code', '')
    },
  })

  const resend = useMutation({
    mutationFn: () => customerApi.resendCode(started.registrationId),
    onSuccess: (sent) => {
      setResendAt(resendTarget(sent.resendAvailableAt))
      setFormError(null)
      setValue('code', '')
      toast.success('Un nouveau code vient de vous être envoyé.')
    },
    onError: (error) => setFormError(error.message),
  })

  const sentTo =
    started.channel === 'Email'
      ? `par e-mail à ${started.maskedDestination}`
      : `par SMS au ${started.maskedDestination}`

  return (
    <CustomerAuthCard
      title="Vérification"
      intro={`Un code à 6 chiffres a été envoyé ${sentTo}. Saisissez-le ci-dessous.`}
    >
      <form
        onSubmit={handleSubmit((values) => {
          setFormError(null)
          verify.mutate(values)
        })}
        noValidate
        className="space-y-5"
      >
        {formError ? <FormAlert>{formError}</FormAlert> : null}
        <Controller
          control={control}
          name="code"
          render={({ field }) => (
            <CodeInput
              label="Code de vérification"
              value={field.value}
              onChange={field.onChange}
              error={errors.code?.message}
              disabled={verify.isPending}
              autoFocus
            />
          )}
        />
        <p className="text-sm text-black/60" aria-live="polite">
          Vous n’avez rien reçu ?{' '}
          {secondsLeft > 0 ? (
            <span>Renvoyer le code dans {formatSeconds(secondsLeft)}</span>
          ) : (
            <button
              type="button"
              onClick={() => resend.mutate()}
              disabled={resend.isPending}
              className="font-medium text-black underline disabled:opacity-50"
            >
              Renvoyer le code
            </button>
          )}
        </p>
        <div className="space-y-3">
          <SubmitButton
            loading={verify.isPending}
            loadingText="Vérification…"
            className={shopButton}
          >
            Créer mon compte
          </SubmitButton>
          <Button
            type="button"
            variant="outline"
            className="h-11 w-full rounded-full"
            onClick={onRestart}
          >
            Modifier mes informations
          </Button>
        </div>
      </form>
    </CustomerAuthCard>
  )
}

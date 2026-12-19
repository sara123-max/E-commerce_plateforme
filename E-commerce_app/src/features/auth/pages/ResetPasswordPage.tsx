import { useState } from 'react'
import { useForm } from 'react-hook-form'
import { zodResolver } from '@hookform/resolvers/zod'
import { useMutation } from '@tanstack/react-query'
import { Link, useLocation, useNavigate, useSearchParams } from 'react-router'
import { toast } from 'sonner'
import { z } from 'zod'
import { TextField } from '@/components/shared/TextField'
import { PasswordField } from '@/components/shared/PasswordField'
import { FormAlert } from '@/components/shared/FormAlert'
import { SubmitButton } from '@/components/shared/SubmitButton'
import { ApiError } from '@/lib/api-client'
import { applyServerErrors } from '@/lib/form-errors'
import { authApi } from '../api/auth-api'
import { AuthCard } from '../components/AuthCard'
import { newPasswordSchema, PASSWORD_HINT } from '../schemas'
import type { ResetWithCodeState } from './ForgotPasswordPage'

const passwordsSchema = z
  .object({
    newPassword: newPasswordSchema,
    confirmPassword: z.string().min(1, 'Confirmez le mot de passe.'),
  })
  .refine((v) => v.newPassword === v.confirmPassword, {
    path: ['confirmPassword'],
    message: 'Les mots de passe ne correspondent pas.',
  })

const codeSchema = z
  .object({
    phone: z.string().trim().min(1, 'Le numéro de téléphone est obligatoire.'),
    code: z
      .string()
      .trim()
      .regex(/^[0-9]{6}$/, 'Le code doit contenir 6 chiffres.'),
    newPassword: newPasswordSchema,
    confirmPassword: z.string().min(1, 'Confirmez le mot de passe.'),
  })
  .refine((v) => v.newPassword === v.confirmPassword, {
    path: ['confirmPassword'],
    message: 'Les mots de passe ne correspondent pas.',
  })

type PasswordsForm = z.infer<typeof passwordsSchema>
type CodeForm = z.infer<typeof codeSchema>

const SUCCESS_MESSAGE =
  'Mot de passe modifié. Connectez-vous avec votre nouveau mot de passe.'

/**
 * New password: with the link received by email (?uid=…&token=…), or with the SMS code
 * (phone-only accounts). Every open session is closed by the server after the change.
 */
export function ResetPasswordPage() {
  const [params] = useSearchParams()
  const userId = params.get('uid')
  const token = params.get('token')

  return userId && token ? (
    <ResetWithLink userId={userId} token={token} />
  ) : (
    <ResetWithCode />
  )
}

function ResetWithLink({ userId, token }: { userId: string; token: string }) {
  const navigate = useNavigate()
  const [formError, setFormError] = useState<string | null>(null)
  const [linkInvalid, setLinkInvalid] = useState(false)

  const {
    register,
    handleSubmit,
    setError,
    formState: { errors },
  } = useForm<PasswordsForm>({
    resolver: zodResolver(passwordsSchema),
    defaultValues: { newPassword: '', confirmPassword: '' },
  })

  const reset = useMutation({
    mutationFn: (values: PasswordsForm) =>
      authApi.resetPassword({ userId, token, ...values }),
    onSuccess: () => {
      toast.success(SUCCESS_MESSAGE)
      navigate('/login', { replace: true })
    },
    onError: (error) => {
      const message = applyServerErrors(error, setError, [
        'newPassword',
        'confirmPassword',
      ])
      // "token" is not a form field: the link itself is invalid or expired.
      setLinkInvalid(
        error instanceof ApiError &&
          Object.keys(error.fieldErrors).some(
            (k) => k.toLowerCase() === 'token'
          )
      )
      setFormError(message)
    },
  })

  return (
    <AuthCard
      eyebrow="Mot de passe oublié"
      title="Nouveau mot de passe"
      footer={
        <Link to="/login" className="text-primary font-medium hover:underline">
          Retour à la connexion
        </Link>
      }
    >
      <form
        onSubmit={handleSubmit((values) => {
          setFormError(null)
          reset.mutate(values)
        })}
        noValidate
        className="space-y-4"
      >
        {formError ? (
          <FormAlert>
            {formError}{' '}
            {linkInvalid ? (
              <Link to="/forgot-password" className="font-medium underline">
                Nouvelle demande
              </Link>
            ) : null}
          </FormAlert>
        ) : null}
        <PasswordField
          label="Nouveau mot de passe"
          autoComplete="new-password"
          className="h-10"
          hint={PASSWORD_HINT}
          error={errors.newPassword?.message}
          {...register('newPassword')}
        />
        <PasswordField
          label="Confirmer le mot de passe"
          autoComplete="new-password"
          className="h-10"
          error={errors.confirmPassword?.message}
          {...register('confirmPassword')}
        />
        <SubmitButton loading={reset.isPending} loadingText="Enregistrement…">
          Enregistrer le mot de passe
        </SubmitButton>
      </form>
    </AuthCard>
  )
}

function ResetWithCode() {
  const navigate = useNavigate()
  const location = useLocation()
  const initialPhone = (location.state as ResetWithCodeState | null)?.phone
  const [formError, setFormError] = useState<string | null>(null)

  const {
    register,
    handleSubmit,
    setError,
    formState: { errors },
  } = useForm<CodeForm>({
    resolver: zodResolver(codeSchema),
    defaultValues: {
      phone: initialPhone ?? '',
      code: '',
      newPassword: '',
      confirmPassword: '',
    },
  })

  const reset = useMutation({
    mutationFn: (values: CodeForm) => authApi.resetPasswordWithCode(values),
    onSuccess: () => {
      toast.success(SUCCESS_MESSAGE)
      navigate('/login', { replace: true })
    },
    onError: (error) =>
      setFormError(
        applyServerErrors(error, setError, [
          'phone',
          'code',
          'newPassword',
          'confirmPassword',
        ])
      ),
  })

  return (
    <AuthCard
      eyebrow="Mot de passe oublié"
      title="Nouveau mot de passe"
      description="Saisissez le code reçu par SMS et choisissez un nouveau mot de passe."
      footer={
        <>
          Pas de code ?{' '}
          <Link
            to="/forgot-password"
            className="text-primary font-medium hover:underline"
          >
            Nouvelle demande
          </Link>
        </>
      }
    >
      <form
        onSubmit={handleSubmit((values) => {
          setFormError(null)
          reset.mutate(values)
        })}
        noValidate
        className="space-y-4"
      >
        {formError ? <FormAlert>{formError}</FormAlert> : null}
        <TextField
          label="Téléphone"
          type="tel"
          autoComplete="tel"
          placeholder="+216 98 123 456"
          className="h-10"
          error={errors.phone?.message}
          {...register('phone')}
        />
        <TextField
          label="Code reçu par SMS"
          inputMode="numeric"
          autoComplete="one-time-code"
          maxLength={6}
          placeholder="6 chiffres"
          className="h-10 tracking-[0.4em]"
          error={errors.code?.message}
          {...register('code')}
        />
        <PasswordField
          label="Nouveau mot de passe"
          autoComplete="new-password"
          className="h-10"
          hint={PASSWORD_HINT}
          error={errors.newPassword?.message}
          {...register('newPassword')}
        />
        <PasswordField
          label="Confirmer le mot de passe"
          autoComplete="new-password"
          className="h-10"
          error={errors.confirmPassword?.message}
          {...register('confirmPassword')}
        />
        <SubmitButton loading={reset.isPending} loadingText="Enregistrement…">
          Enregistrer le mot de passe
        </SubmitButton>
      </form>
    </AuthCard>
  )
}

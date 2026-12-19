import { useState } from 'react'
import { Controller, useForm } from 'react-hook-form'
import { zodResolver } from '@hookform/resolvers/zod'
import { useMutation } from '@tanstack/react-query'
import { Link, useNavigate } from 'react-router'
import { toast } from 'sonner'
import { z } from 'zod'
import { Button } from '@/components/ui/button'
import { CodeInput } from '@/components/shared/CodeInput'
import { FormAlert } from '@/components/shared/FormAlert'
import { PasswordField } from '@/components/shared/PasswordField'
import { SubmitButton } from '@/components/shared/SubmitButton'
import { TextField } from '@/components/shared/TextField'
import { applyServerErrors } from '@/lib/form-errors'
import {
  identifierSchema,
  newPasswordSchema,
  PASSWORD_HINT,
} from '@/features/auth/schemas'
import { customerApi } from './customer-api'
import { CustomerAuthCard, shopButton } from './CustomerAuthCard'

const identifierForm = z.object({ identifier: identifierSchema })
type IdentifierForm = z.infer<typeof identifierForm>

const resetForm = z
  .object({
    code: z.string().regex(/^[0-9]{6}$/, 'Saisissez les 6 chiffres du code.'),
    newPassword: newPasswordSchema,
    confirmPassword: z.string(),
  })
  .refine((v) => v.newPassword === v.confirmPassword, {
    path: ['confirmPassword'],
    message: 'Les mots de passe ne correspondent pas.',
  })
type ResetForm = z.infer<typeof resetForm>

/**
 * Forgotten password (D27): the customer receives a 6-digit code by email or SMS, then chooses a new
 * password. Same answer whether the account exists or not. Every open session is closed afterwards.
 */
export function CustomerForgotPasswordPage() {
  const [sent, setSent] = useState<{
    identifier: string
    message: string
  } | null>(null)

  return sent ? (
    <ResetStep
      identifier={sent.identifier}
      message={sent.message}
      onBack={() => setSent(null)}
    />
  ) : (
    <RequestStep onSent={setSent} />
  )
}

function RequestStep({
  onSent,
}: {
  onSent: (sent: { identifier: string; message: string }) => void
}) {
  const [formError, setFormError] = useState<string | null>(null)
  const {
    register,
    handleSubmit,
    setError,
    formState: { errors },
  } = useForm<IdentifierForm>({
    resolver: zodResolver(identifierForm),
    defaultValues: { identifier: '' },
  })

  const request = useMutation({
    mutationFn: (v: IdentifierForm) => customerApi.forgotPassword(v.identifier),
    onSuccess: (answer, v) =>
      onSent({ identifier: v.identifier, message: answer.message }),
    onError: (error) =>
      setFormError(applyServerErrors(error, setError, ['identifier'])),
  })

  return (
    <CustomerAuthCard
      title="Mot de passe oublié"
      intro="Indiquez l’e-mail ou le téléphone de votre compte : nous vous enverrons un code."
      footer={
        <Link to="/login" className="font-medium text-black underline">
          Retour à la connexion
        </Link>
      }
    >
      <form
        onSubmit={handleSubmit((values) => {
          setFormError(null)
          request.mutate(values)
        })}
        noValidate
        className="space-y-4"
      >
        {formError ? <FormAlert>{formError}</FormAlert> : null}
        <TextField
          label="E-mail ou téléphone"
          autoComplete="username"
          className="h-10"
          error={errors.identifier?.message}
          {...register('identifier')}
        />
        <SubmitButton
          loading={request.isPending}
          loadingText="Envoi…"
          className={shopButton}
        >
          Recevoir un code
        </SubmitButton>
      </form>
    </CustomerAuthCard>
  )
}

function ResetStep({
  identifier,
  message,
  onBack,
}: {
  identifier: string
  message: string
  onBack: () => void
}) {
  const navigate = useNavigate()
  const [formError, setFormError] = useState<string | null>(null)
  const {
    control,
    register,
    handleSubmit,
    setError,
    setValue,
    formState: { errors },
  } = useForm<ResetForm>({
    resolver: zodResolver(resetForm),
    defaultValues: { code: '', newPassword: '', confirmPassword: '' },
  })

  const reset = useMutation({
    mutationFn: (v: ResetForm) =>
      customerApi.resetPassword({ identifier, ...v }),
    onSuccess: () => {
      toast.success(
        'Votre mot de passe a été modifié. Connectez-vous avec le nouveau.'
      )
      navigate('/login', { replace: true })
    },
    onError: (error) => {
      setFormError(
        applyServerErrors(error, setError, [
          'code',
          'newPassword',
          'confirmPassword',
        ])
      )
      setValue('code', '')
    },
  })

  return (
    <CustomerAuthCard title="Nouveau mot de passe" intro={message}>
      <form
        onSubmit={handleSubmit((values) => {
          setFormError(null)
          reset.mutate(values)
        })}
        noValidate
        className="space-y-4"
      >
        {formError ? <FormAlert>{formError}</FormAlert> : null}
        <Controller
          control={control}
          name="code"
          render={({ field }) => (
            <CodeInput
              label="Code reçu"
              value={field.value}
              onChange={field.onChange}
              error={errors.code?.message}
              disabled={reset.isPending}
              autoFocus
            />
          )}
        />
        <PasswordField
          label="Nouveau mot de passe"
          autoComplete="new-password"
          hint={PASSWORD_HINT}
          className="h-10"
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
        <div className="space-y-3">
          <SubmitButton
            loading={reset.isPending}
            loadingText="Enregistrement…"
            className={shopButton}
          >
            Changer mon mot de passe
          </SubmitButton>
          <Button
            type="button"
            variant="outline"
            className="h-11 w-full rounded-full"
            onClick={onBack}
          >
            Demander un autre code
          </Button>
        </div>
      </form>
    </CustomerAuthCard>
  )
}

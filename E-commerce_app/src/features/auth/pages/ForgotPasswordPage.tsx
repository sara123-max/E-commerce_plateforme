import { useState } from 'react'
import { useForm } from 'react-hook-form'
import { zodResolver } from '@hookform/resolvers/zod'
import { useMutation } from '@tanstack/react-query'
import { Link } from 'react-router'
import { z } from 'zod'
import { Button } from '@/components/ui/button'
import { TextField } from '@/components/shared/TextField'
import { FormAlert } from '@/components/shared/FormAlert'
import { SubmitButton } from '@/components/shared/SubmitButton'
import { applyServerErrors } from '@/lib/form-errors'
import { authApi } from '../api/auth-api'
import type { ForgotPasswordResponse } from '../api/types'
import { AuthCard } from '../components/AuthCard'
import { identifierSchema } from '../schemas'

const schema = z.object({ identifier: identifierSchema })
type ForgotForm = z.infer<typeof schema>

/** Navigation state of the SMS-code reset page (the phone never goes into the URL). */
export interface ResetWithCodeState {
  phone?: string
}

/**
 * Forgot password (US-005, D17). The answer is the same whether the account exists or not:
 * email accounts get a link, phone-only accounts get an SMS code.
 */
export function ForgotPasswordPage() {
  const [sent, setSent] = useState<{
    response: ForgotPasswordResponse
    identifier: string
  } | null>(null)
  const [formError, setFormError] = useState<string | null>(null)

  const {
    register,
    handleSubmit,
    setError,
    formState: { errors },
  } = useForm<ForgotForm>({
    resolver: zodResolver(schema),
    defaultValues: { identifier: '' },
  })

  const request = useMutation({
    mutationFn: (values: ForgotForm) =>
      authApi.forgotPassword(values.identifier),
    onSuccess: (response, values) =>
      setSent({ response, identifier: values.identifier }),
    onError: (error) =>
      setFormError(applyServerErrors(error, setError, ['identifier'])),
  })

  if (sent) {
    const bySms = sent.response.channel === 'Sms'
    const codeState: ResetWithCodeState = { phone: sent.identifier }

    return (
      <AuthCard eyebrow="Mot de passe oublié" title="Vérifiez vos messages">
        <div className="space-y-4">
          <FormAlert variant="info">{sent.response.message}</FormAlert>
          <p className="text-muted-foreground text-sm">
            {bySms
              ? 'Le code est valable 10 minutes.'
              : 'Le lien est valable 1 heure. Pensez à vérifier vos courriers indésirables.'}
          </p>
          {bySms ? (
            <Button asChild className="h-10 w-full font-semibold">
              <Link to="/reset-password" state={codeState}>
                Saisir le code
              </Link>
            </Button>
          ) : null}
          <Button asChild variant="outline" className="h-10 w-full">
            <Link to="/login">Retour à la connexion</Link>
          </Button>
        </div>
      </AuthCard>
    )
  }

  return (
    <AuthCard
      eyebrow="Mot de passe oublié"
      title="Réinitialiser"
      description="Indiquez l'adresse e-mail ou le numéro de téléphone de votre compte. Nous vous enverrons un lien (e-mail) ou un code (SMS)."
      footer={
        <Link to="/login" className="text-primary font-medium hover:underline">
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
          placeholder="nom@exemple.com ou 98 123 456"
          className="h-10"
          error={errors.identifier?.message}
          {...register('identifier')}
        />
        <SubmitButton loading={request.isPending} loadingText="Envoi…">
          Envoyer
        </SubmitButton>
      </form>
    </AuthCard>
  )
}

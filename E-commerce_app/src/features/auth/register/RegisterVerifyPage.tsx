import { useState } from 'react'
import { Controller, useForm } from 'react-hook-form'
import { zodResolver } from '@hookform/resolvers/zod'
import { useMutation } from '@tanstack/react-query'
import { Link, Navigate, useNavigate } from 'react-router'
import { toast } from 'sonner'
import { z } from 'zod'
import { Button } from '@/components/ui/button'
import { CodeInput } from '@/components/shared/CodeInput'
import { FormAlert } from '@/components/shared/FormAlert'
import { SubmitButton } from '@/components/shared/SubmitButton'
import { formatSeconds, useCountdown } from '@/hooks/use-countdown'
import { ApiError } from '@/lib/api-client'
import { applyServerErrors } from '@/lib/form-errors'
import { authApi } from '../api/auth-api'
import { AuthCard } from '../components/AuthCard'
import { StepProgress } from '../components/StepProgress'
import { useRegistrationFlow } from './registration-flow'

const schema = z.object({
  code: z.string().regex(/^[0-9]{6}$/, 'Saisissez les 6 chiffres du code.'),
})
type CodeForm = z.infer<typeof schema>

/** The server gives the date; the client clock may differ, so the wait never exceeds 60 s. */
function resendTarget(resendAvailableAt: string) {
  const wait = Date.parse(resendAvailableAt) - Date.now()
  return Date.now() + Math.min(Math.max(wait, 0), 60_000)
}

function isExpiredRegistration(error: unknown) {
  return (
    error instanceof ApiError &&
    Object.keys(error.fieldErrors).some(
      (k) => k.toLowerCase() === 'registrationid'
    )
  )
}

/**
 * Sign-up step 2 (Figma "Étape 2 sur 3 — Vérification"): 6-digit code sent by email or SMS,
 * with a countdown before a new code can be requested.
 */
export function RegisterVerifyPage() {
  const flow = useRegistrationFlow()
  const navigate = useNavigate()
  const [formError, setFormError] = useState<string | null>(null)
  const [expired, setExpired] = useState(false)
  const [resendAt, setResendAt] = useState<number | null>(() =>
    flow.started ? resendTarget(flow.started.resendAvailableAt) : null
  )
  const secondsLeft = useCountdown(resendAt)

  const {
    control,
    handleSubmit,
    setError,
    setValue,
    formState: { errors },
  } = useForm<CodeForm>({
    resolver: zodResolver(schema),
    defaultValues: { code: '' },
  })

  const verify = useMutation({
    mutationFn: (values: CodeForm) =>
      authApi.verify(flow.started!.registrationId, values.code),
    onSuccess: (verified) => {
      flow.setVerified(verified)
      navigate('/register/shop')
    },
    onError: (error) => {
      setExpired(isExpiredRegistration(error))
      setFormError(applyServerErrors(error, setError, ['code']))
      setValue('code', '')
    },
  })

  const resend = useMutation({
    mutationFn: () => authApi.resendCode(flow.started!.registrationId),
    onSuccess: (sent) => {
      setResendAt(resendTarget(sent.resendAvailableAt))
      setFormError(null)
      setValue('code', '')
      toast.success('Un nouveau code vient de vous être envoyé.')
    },
    onError: (error) => {
      setExpired(isExpiredRegistration(error))
      setFormError(error instanceof Error ? error.message : null)
    },
  })

  if (!flow.started) {
    return <Navigate to="/register" replace />
  }

  const { channel, maskedDestination } = flow.started
  const sentTo =
    channel === 'Email'
      ? `par e-mail à ${maskedDestination}`
      : `par SMS au ${maskedDestination}`

  return (
    <AuthCard
      eyebrow="Étape 2 sur 3 — Vérification"
      hiddenTitle="Vérifier mon compte"
      progress={<StepProgress step={2} />}
    >
      <form
        onSubmit={handleSubmit((values) => {
          setFormError(null)
          verify.mutate(values)
        })}
        noValidate
        className="space-y-5"
      >
        <p className="text-muted-foreground">
          Un code à 6 chiffres a été envoyé {sentTo}. Saisissez-le ci-dessous.
        </p>

        {formError ? (
          <FormAlert>
            {formError}{' '}
            {expired ? (
              <Link to="/register" className="font-medium underline">
                Recommencer l'inscription
              </Link>
            ) : null}
          </FormAlert>
        ) : null}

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

        <p className="text-muted-foreground text-sm" aria-live="polite">
          Vous n'avez rien reçu ?{' '}
          {secondsLeft > 0 ? (
            <span>Renvoyer le code dans {formatSeconds(secondsLeft)}</span>
          ) : (
            <button
              type="button"
              onClick={() => resend.mutate()}
              disabled={resend.isPending}
              className="text-primary font-medium hover:underline disabled:opacity-50"
            >
              Renvoyer le code
            </button>
          )}
        </p>

        <div className="space-y-3">
          <SubmitButton loading={verify.isPending} loadingText="Vérification…">
            Vérifier le code
          </SubmitButton>
          <Button
            type="button"
            variant="outline"
            className="h-10 w-full"
            onClick={() => navigate('/register')}
          >
            Retour
          </Button>
        </div>
      </form>
    </AuthCard>
  )
}

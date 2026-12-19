import { useState, type ComponentProps } from 'react'
import { useForm } from 'react-hook-form'
import { zodResolver } from '@hookform/resolvers/zod'
import { useMutation } from '@tanstack/react-query'
import { Link, Navigate } from 'react-router'
import { toast } from 'sonner'
import { z } from 'zod'
import { TextField } from '@/components/shared/TextField'
import { FormAlert } from '@/components/shared/FormAlert'
import { SubmitButton } from '@/components/shared/SubmitButton'
import { Input } from '@/components/ui/input'
import { Label } from '@/components/ui/label'
import { ApiError } from '@/lib/api-client'
import { applyServerErrors } from '@/lib/form-errors'
import { authApi } from '../api/auth-api'
import { AuthCard } from '../components/AuthCard'
import { StepProgress } from '../components/StepProgress'
import { startSession } from '../session/session'
import {
  PLATFORM_DOMAIN,
  suggestSubdomain,
  useRegistrationFlow,
} from './registration-flow'

const SUBDOMAIN_RULE =
  '3 à 63 caractères : lettres minuscules, chiffres et tirets (pas de tiret au début ni à la fin).'

const schema = z.object({
  fullName: z
    .string()
    .trim()
    .min(1, 'Le nom complet est obligatoire.')
    .max(150, 'Le nom complet est trop long (150 caractères maximum).'),
  storeName: z
    .string()
    .trim()
    .min(1, 'Le nom de la boutique est obligatoire.')
    .max(200, 'Le nom de la boutique est trop long (200 caractères maximum).'),
  subdomain: z
    .string()
    .trim()
    .toLowerCase()
    .min(1, 'Le sous-domaine est obligatoire.')
    .regex(/^[a-z0-9](?:[a-z0-9-]{1,61}[a-z0-9])$/, SUBDOMAIN_RULE),
})
type ShopForm = z.infer<typeof schema>

function ticketExpired(error: unknown) {
  return (
    error instanceof ApiError &&
    Object.keys(error.fieldErrors).some((k) =>
      ['registrationticket', 'registrationid'].includes(k.toLowerCase())
    )
  )
}

/**
 * Sign-up step 3 (Figma "Étape 3 sur 3 — Informations de la boutique"): creates the account,
 * the shop with its Owner and the 14-day trial in one go, then signs in. No role dropdown:
 * the person who signs up is always the Owner.
 */
export function RegisterShopPage() {
  const flow = useRegistrationFlow()
  const [formError, setFormError] = useState<string | null>(null)
  const [restart, setRestart] = useState(false)

  const {
    register,
    handleSubmit,
    setError,
    setValue,
    getFieldState,
    formState: { errors },
  } = useForm<ShopForm>({
    resolver: zodResolver(schema),
    defaultValues: { fullName: '', storeName: '', subdomain: '' },
  })

  const complete = useMutation({
    mutationFn: (values: ShopForm) =>
      authApi.completeRegistration({
        registrationId: flow.started!.registrationId,
        registrationTicket: flow.verified!.registrationTicket,
        ...values,
      }),
    onSuccess: (session) => {
      toast.success(
        'Votre boutique est créée ! Votre essai gratuit de 14 jours commence.'
      )
      // The GuestOnly guard opens the dashboard as soon as the session starts.
      startSession(session)
    },
    onError: (error) => {
      setRestart(ticketExpired(error))
      setFormError(
        applyServerErrors(error, setError, [
          'fullName',
          'storeName',
          'subdomain',
        ])
      )
    },
  })

  if (!flow.started) {
    return <Navigate to="/register" replace />
  }
  if (!flow.verified) {
    return <Navigate to="/register/verify" replace />
  }

  const storeName = register('storeName')
  const subdomain = register('subdomain')

  return (
    <AuthCard
      eyebrow="Étape 3 sur 3 — Informations de la boutique"
      hiddenTitle="Ma boutique"
      progress={<StepProgress step={3} />}
    >
      <form
        onSubmit={handleSubmit((values) => {
          setFormError(null)
          complete.mutate(values)
        })}
        noValidate
        className="space-y-4"
      >
        {formError ? (
          <FormAlert>
            {formError}{' '}
            {restart ? (
              <Link to="/register" className="font-medium underline">
                Recommencer l'inscription
              </Link>
            ) : null}
          </FormAlert>
        ) : null}

        <TextField
          label="Nom complet"
          autoComplete="name"
          placeholder="Prénom et nom"
          className="h-10"
          error={errors.fullName?.message}
          {...register('fullName')}
        />
        <TextField
          label="Nom de la boutique"
          autoComplete="organization"
          placeholder="Ex : Fashion Store"
          className="h-10"
          error={errors.storeName?.message}
          {...storeName}
          onChange={(event) => {
            void storeName.onChange(event)
            // Suggest the subdomain until the user writes their own.
            if (!getFieldState('subdomain').isDirty) {
              setValue('subdomain', suggestSubdomain(event.target.value))
            }
          }}
        />

        <SubdomainField
          error={errors.subdomain?.message}
          inputProps={{
            ...subdomain,
            onChange: (event) => {
              event.target.value = event.target.value.toLowerCase()
              return subdomain.onChange(event)
            },
          }}
        />

        <SubmitButton
          loading={complete.isPending}
          loadingText="Création de votre boutique…"
        >
          Créer mon compte
        </SubmitButton>
      </form>
    </AuthCard>
  )
}

/** "fashion" + ".tunishop.com" suffix (Figma). */
function SubdomainField({
  error,
  inputProps,
}: {
  error?: string
  inputProps: ComponentProps<typeof Input>
}) {
  const id = 'register-subdomain'
  const descriptionId = `${id}-description`
  return (
    <div className="space-y-2">
      <Label htmlFor={id}>Sous-domaine</Label>
      <div className="flex items-center gap-2">
        <Input
          id={id}
          placeholder="fashion"
          autoComplete="off"
          autoCapitalize="none"
          spellCheck={false}
          className="h-10"
          aria-invalid={error ? true : undefined}
          aria-describedby={descriptionId}
          {...inputProps}
        />
        <span className="text-muted-foreground shrink-0 text-sm">
          .{PLATFORM_DOMAIN}
        </span>
      </div>
      {error ? (
        <p id={descriptionId} role="alert" className="text-destructive text-sm">
          {error}
        </p>
      ) : (
        <p id={descriptionId} className="text-muted-foreground text-sm">
          L'adresse de votre boutique. {SUBDOMAIN_RULE}
        </p>
      )}
    </div>
  )
}

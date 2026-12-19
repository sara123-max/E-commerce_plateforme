import { useState } from 'react'
import { useForm, useWatch } from 'react-hook-form'
import { zodResolver } from '@hookform/resolvers/zod'
import { useMutation } from '@tanstack/react-query'
import { Link, useNavigate } from 'react-router'
import { ArrowRight, Mail, MessageSquare } from 'lucide-react'
import { z } from 'zod'
import { TextField } from '@/components/shared/TextField'
import { PasswordField } from '@/components/shared/PasswordField'
import { FormAlert } from '@/components/shared/FormAlert'
import { SubmitButton } from '@/components/shared/SubmitButton'
import { applyServerErrors } from '@/lib/form-errors'
import { cn } from '@/lib/utils'
import { authApi } from '../api/auth-api'
import { AuthCard } from '../components/AuthCard'
import { StepProgress } from '../components/StepProgress'
import { newPasswordSchema, PASSWORD_HINT } from '../schemas'
import { useRegistrationFlow } from './registration-flow'

const schema = z
  .object({
    channel: z.enum(['Email', 'Sms']),
    email: z.string().trim(),
    phone: z.string().trim(),
    password: newPasswordSchema,
    confirmPassword: z.string().min(1, 'Confirmez le mot de passe.'),
  })
  .superRefine((v, ctx) => {
    if (v.channel === 'Email') {
      if (!v.email) {
        ctx.addIssue({
          code: 'custom',
          path: ['email'],
          message: "L'adresse e-mail est obligatoire.",
        })
      } else if (!z.email().safeParse(v.email).success) {
        ctx.addIssue({
          code: 'custom',
          path: ['email'],
          message: 'Adresse e-mail invalide.',
        })
      }
    } else if (!v.phone) {
      ctx.addIssue({
        code: 'custom',
        path: ['phone'],
        message: 'Le numéro de téléphone est obligatoire.',
      })
    } else if (
      !/^(\+|00)?[0-9]{8,15}$/.test(v.phone.replace(/[\s.()-]/g, ''))
    ) {
      ctx.addIssue({
        code: 'custom',
        path: ['phone'],
        message: 'Numéro de téléphone invalide.',
      })
    }
    if (v.password !== v.confirmPassword) {
      ctx.addIssue({
        code: 'custom',
        path: ['confirmPassword'],
        message: 'Les mots de passe ne correspondent pas.',
      })
    }
  })

type AccountForm = z.infer<typeof schema>

const channels = [
  { value: 'Email', label: 'E-mail', icon: Mail },
  { value: 'Sms', label: 'SMS', icon: MessageSquare },
] as const

/**
 * Sign-up step 1 (Figma "Étape 1 sur 3 — Informations du compte"): email OR phone (the user
 * chooses where the code is sent) + password. No account is created yet (D18). No role choice:
 * whoever signs up becomes the Owner of the new shop.
 */
export function RegisterAccountPage() {
  const navigate = useNavigate()
  const flow = useRegistrationFlow()
  const [formError, setFormError] = useState<string | null>(null)

  const {
    register,
    handleSubmit,
    setError,
    setValue,
    control,
    clearErrors,
    formState: { errors },
  } = useForm<AccountForm>({
    resolver: zodResolver(schema),
    defaultValues: {
      channel: flow.contact?.channel ?? 'Email',
      email: flow.contact?.email ?? '',
      phone: flow.contact?.phone ?? '',
      password: '',
      confirmPassword: '',
    },
  })
  const channel = useWatch({ control, name: 'channel' })

  const start = useMutation({
    mutationFn: (values: AccountForm) =>
      authApi.register({
        email: values.channel === 'Email' ? values.email : null,
        phone: values.channel === 'Sms' ? values.phone : null,
        password: values.password,
        confirmPassword: values.confirmPassword,
      }),
    onSuccess: (started, values) => {
      flow.setContact({
        channel: values.channel,
        email: values.email,
        phone: values.phone,
      })
      flow.setStarted(started)
      flow.setVerified(null)
      navigate('/register/verify')
    },
    onError: (error) =>
      setFormError(
        applyServerErrors(error, setError, [
          'email',
          'phone',
          'password',
          'confirmPassword',
        ])
      ),
  })

  return (
    <AuthCard
      eyebrow="Étape 1 sur 3 — Informations du compte"
      hiddenTitle="Créer ma boutique"
      progress={<StepProgress step={1} />}
      footer={
        <>
          Vous avez déjà un compte ?{' '}
          <Link
            to="/login"
            className="text-primary font-medium hover:underline"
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

        <fieldset className="space-y-2">
          <legend className="text-sm font-medium">Recevoir le code par</legend>
          <div className="bg-muted grid grid-cols-2 gap-1 rounded-lg p-1">
            {channels.map(({ value, label, icon: Icon }) => (
              <label
                key={value}
                className={cn(
                  'has-focus-visible:ring-ring/50 flex h-9 cursor-pointer items-center justify-center gap-2 rounded-md text-sm font-medium transition-colors has-focus-visible:ring-3',
                  channel === value
                    ? 'bg-background text-foreground shadow-sm'
                    : 'text-muted-foreground hover:text-foreground'
                )}
              >
                <input
                  type="radio"
                  value={value}
                  className="sr-only"
                  checked={channel === value}
                  onChange={() => {
                    setValue('channel', value)
                    clearErrors(['email', 'phone'])
                  }}
                />
                <Icon className="size-4" aria-hidden />
                {label}
              </label>
            ))}
          </div>
        </fieldset>

        {channel === 'Email' ? (
          <TextField
            label="Adresse e-mail"
            type="email"
            autoComplete="email"
            placeholder="nom@exemple.com"
            className="h-10"
            error={errors.email?.message}
            {...register('email')}
          />
        ) : (
          <TextField
            label="Téléphone"
            type="tel"
            autoComplete="tel"
            placeholder="+216 XX XXX XXX"
            className="h-10"
            error={errors.phone?.message}
            {...register('phone')}
          />
        )}

        <PasswordField
          label="Mot de passe"
          autoComplete="new-password"
          placeholder="8 caractères minimum"
          className="h-10"
          hint={PASSWORD_HINT}
          error={errors.password?.message}
          {...register('password')}
        />
        <PasswordField
          label="Confirmer le mot de passe"
          autoComplete="new-password"
          placeholder="Ressaisir le mot de passe"
          className="h-10"
          error={errors.confirmPassword?.message}
          {...register('confirmPassword')}
        />

        <SubmitButton loading={start.isPending} loadingText="Envoi du code…">
          Continuer
          <ArrowRight aria-hidden />
        </SubmitButton>
      </form>
    </AuthCard>
  )
}

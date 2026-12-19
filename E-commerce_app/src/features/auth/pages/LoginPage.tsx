import { useState } from 'react'
import { useForm } from 'react-hook-form'
import { zodResolver } from '@hookform/resolvers/zod'
import { useMutation } from '@tanstack/react-query'
import { Link, useLocation } from 'react-router'
import { ArrowRight } from 'lucide-react'
import { toast } from 'sonner'
import { z } from 'zod'
import { TextField } from '@/components/shared/TextField'
import { PasswordField } from '@/components/shared/PasswordField'
import { FormAlert } from '@/components/shared/FormAlert'
import { SubmitButton } from '@/components/shared/SubmitButton'
import { applyServerErrors } from '@/lib/form-errors'
import { authApi } from '../api/auth-api'
import { AuthCard } from '../components/AuthCard'
import { identifierSchema } from '../schemas'
import { startSession } from '../session/session'
import type { LoginRedirectState } from '../routes/guards'

const schema = z.object({
  identifier: identifierSchema,
  password: z.string().min(1, 'Le mot de passe est obligatoire.'),
})

type LoginForm = z.infer<typeof schema>

/** Login with email OR phone + password (Figma "Log in", phone option added). */
export function LoginPage() {
  const location = useLocation()
  const redirectState = location.state as LoginRedirectState | null
  const [formError, setFormError] = useState<string | null>(null)

  const {
    register,
    handleSubmit,
    setError,
    formState: { errors },
  } = useForm<LoginForm>({
    resolver: zodResolver(schema),
    defaultValues: { identifier: '', password: '' },
  })

  const login = useMutation({
    mutationFn: (values: LoginForm) =>
      authApi.login(values.identifier, values.password),
    onSuccess: (session) => {
      toast.success(`Bienvenue, ${session.user.fullName} !`)
      // The GuestOnly guard redirects (back to the requested page or to the user's home).
      startSession(session)
    },
    onError: (error) => {
      setFormError(
        applyServerErrors(error, setError, ['identifier', 'password'])
      )
    },
  })

  const onSubmit = handleSubmit((values) => {
    setFormError(null)
    login.mutate(values)
  })

  return (
    <AuthCard
      eyebrow="Bon retour !"
      title="Connexion"
      footer={
        <>
          Vous n'avez pas de compte ?{' '}
          <Link
            to="/register"
            className="text-primary font-medium hover:underline"
          >
            Créer ma boutique
          </Link>
        </>
      }
    >
      <form onSubmit={onSubmit} noValidate className="space-y-4">
        {redirectState?.expired ? (
          <FormAlert variant="info">
            Votre session a expiré. Reconnectez-vous pour continuer.
          </FormAlert>
        ) : null}
        {formError ? <FormAlert>{formError}</FormAlert> : null}

        <TextField
          label="E-mail ou téléphone"
          autoComplete="username"
          placeholder="nom@exemple.com ou 98 123 456"
          className="h-10"
          error={errors.identifier?.message}
          {...register('identifier')}
        />
        <PasswordField
          label="Mot de passe"
          autoComplete="current-password"
          className="h-10"
          error={errors.password?.message}
          labelAction={
            <Link
              to="/forgot-password"
              className="text-muted-foreground hover:text-primary text-xs hover:underline"
            >
              Mot de passe oublié ?
            </Link>
          }
          {...register('password')}
        />

        <SubmitButton loading={login.isPending} loadingText="Connexion…">
          Se connecter
          <ArrowRight aria-hidden />
        </SubmitButton>
      </form>
    </AuthCard>
  )
}

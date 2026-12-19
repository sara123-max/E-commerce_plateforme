import { useState } from 'react'
import { useForm } from 'react-hook-form'
import { zodResolver } from '@hookform/resolvers/zod'
import { useMutation, useQueryClient } from '@tanstack/react-query'
import { Link, useLocation } from 'react-router'
import { toast } from 'sonner'
import { z } from 'zod'
import { TextField } from '@/components/shared/TextField'
import { PasswordField } from '@/components/shared/PasswordField'
import { FormAlert } from '@/components/shared/FormAlert'
import { SubmitButton } from '@/components/shared/SubmitButton'
import { applyServerErrors } from '@/lib/form-errors'
import { identifierSchema } from '@/features/auth/schemas'
import { moveBrowserCartToAccount } from '../cart/use-cart'
import { customerApi } from './customer-api'
import { startCustomerSession } from './customer-session'
import { CustomerAuthCard, shopButton } from './CustomerAuthCard'
import type { CustomerLoginState } from './guards'

const schema = z.object({
  identifier: identifierSchema,
  password: z.string().min(1, 'Le mot de passe est obligatoire.'),
})
type LoginForm = z.infer<typeof schema>

/** Customer login on this shop (email or phone + password). */
export function CustomerLoginPage() {
  const location = useLocation()
  const redirect = location.state as CustomerLoginState | null
  const queryClient = useQueryClient()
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
      customerApi.login(values.identifier, values.password),
    onSuccess: async (session) => {
      startCustomerSession(session)
      // D26: the cart filled before login joins the account.
      await moveBrowserCartToAccount(queryClient)
      toast.success(`Bonjour, ${session.customer.fullName} !`)
      // CustomerGuestOnly then sends the customer back to the page they came from.
    },
    onError: (error) =>
      setFormError(
        applyServerErrors(error, setError, ['identifier', 'password'])
      ),
  })

  return (
    <CustomerAuthCard
      title="Connexion"
      intro="Connectez-vous pour commander et suivre vos commandes."
      footer={
        <>
          Pas encore de compte ?{' '}
          <Link
            to="/register"
            state={redirect}
            className="font-medium text-black underline"
          >
            Créer un compte
          </Link>
        </>
      }
    >
      <form
        onSubmit={handleSubmit((values) => {
          setFormError(null)
          login.mutate(values)
        })}
        noValidate
        className="space-y-4"
      >
        {redirect?.expired ? (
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
              className="text-xs text-black/60 hover:underline"
            >
              Mot de passe oublié ?
            </Link>
          }
          {...register('password')}
        />
        <SubmitButton
          loading={login.isPending}
          loadingText="Connexion…"
          className={shopButton}
        >
          Se connecter
        </SubmitButton>
      </form>
    </CustomerAuthCard>
  )
}

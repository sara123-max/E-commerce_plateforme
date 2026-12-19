import { useState } from 'react'
import { useForm } from 'react-hook-form'
import { zodResolver } from '@hookform/resolvers/zod'
import { useMutation } from '@tanstack/react-query'
import { Lock } from 'lucide-react'
import { toast } from 'sonner'
import { z } from 'zod'
import { FormAlert } from '@/components/shared/FormAlert'
import { SubmitButton } from '@/components/shared/SubmitButton'
import { TextField } from '@/components/shared/TextField'
import { applyServerErrors } from '@/lib/form-errors'
import { customerApi } from '../customer/customer-api'
import { shopButton } from '../customer/CustomerAuthCard'
import {
  updateCustomerProfile,
  useCustomerSession,
} from '../customer/customer-session'

const schema = z.object({
  fullName: z
    .string()
    .trim()
    .min(1, 'Le nom complet est obligatoire.')
    .max(150, 'Le nom est trop long.'),
})
type ProfileForm = z.infer<typeof schema>

/** Mon profil (US-075): the customer's name. The email / phone used to log in is shown, not editable. */
export function ProfilePage() {
  const session = useCustomerSession()
  const customer =
    session.status === 'authenticated' ? session.session.customer : null
  const [formError, setFormError] = useState<string | null>(null)

  const {
    register,
    handleSubmit,
    setError,
    reset,
    formState: { errors, isDirty },
  } = useForm<ProfileForm>({
    resolver: zodResolver(schema),
    defaultValues: { fullName: customer?.fullName ?? '' },
  })

  const save = useMutation({
    mutationFn: (values: ProfileForm) =>
      customerApi.updateProfile(values.fullName),
    onSuccess: (profile) => {
      updateCustomerProfile(profile)
      reset({ fullName: profile.fullName })
      toast.success('Profil enregistré.')
    },
    onError: (error) =>
      setFormError(applyServerErrors(error, setError, ['fullName'])),
  })

  if (!customer) return null

  return (
    <section aria-labelledby="profile-title">
      <h2 id="profile-title" className="mb-4 text-2xl font-bold">
        Mon profil
      </h2>
      <form
        onSubmit={handleSubmit((values) => {
          setFormError(null)
          save.mutate(values)
        })}
        noValidate
        className="max-w-xl space-y-5 rounded-2xl border border-black/10 p-5 md:p-6"
      >
        {formError ? <FormAlert>{formError}</FormAlert> : null}
        <TextField
          label="Nom complet"
          autoComplete="name"
          maxLength={150}
          error={errors.fullName?.message}
          {...register('fullName')}
        />
        <div className="space-y-2">
          <p className="text-sm font-medium">Identifiant de connexion</p>
          <p className="flex items-center gap-2 rounded-lg bg-[#F0F0F0] px-3 py-2.5 text-sm">
            <Lock className="size-4 shrink-0 text-black/40" aria-hidden />
            {customer.email ?? customer.phone}
          </p>
          <p className="text-sm text-black/60">
            {customer.email ? 'Votre e-mail' : 'Votre téléphone'} sert à vous
            connecter et ne peut pas être modifié pour le moment.
          </p>
        </div>
        <SubmitButton
          loading={save.isPending}
          loadingText="Enregistrement…"
          disabled={!isDirty}
          className={`${shopButton} w-auto px-8`}
        >
          Enregistrer
        </SubmitButton>
      </form>
    </section>
  )
}

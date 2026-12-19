import { useState } from 'react'
import { useForm } from 'react-hook-form'
import { zodResolver } from '@hookform/resolvers/zod'
import { useMutation, useQueryClient } from '@tanstack/react-query'
import { z } from 'zod'
import { Button } from '@/components/ui/button'
import { FormAlert } from '@/components/shared/FormAlert'
import { SelectField } from '@/components/shared/SelectField'
import { SubmitButton } from '@/components/shared/SubmitButton'
import { TextField } from '@/components/shared/TextField'
import { applyServerErrors } from '@/lib/form-errors'
import {
  addressesApi,
  addressesKey,
  useGovernorates,
  type CustomerAddress,
} from './addresses-api'
import { shopButton } from './CustomerAuthCard'

const schema = z.object({
  label: z
    .string()
    .trim()
    .max(50, 'Le libellé est trop long (50 caractères au plus).'),
  fullName: z
    .string()
    .trim()
    .min(1, 'Le nom du destinataire est obligatoire.')
    .max(150, 'Le nom est trop long.'),
  phone: z
    .string()
    .trim()
    .min(8, 'Numéro de téléphone invalide.')
    .max(20, 'Numéro de téléphone invalide.'),
  street: z
    .string()
    .trim()
    .min(1, 'L’adresse est obligatoire.')
    .max(300, 'L’adresse est trop longue.'),
  city: z
    .string()
    .trim()
    .min(1, 'La ville est obligatoire.')
    .max(100, 'Le nom de la ville est trop long.'),
  governorate: z.string().min(1, 'Choisissez un gouvernorat.'),
  postalCode: z
    .string()
    .trim()
    .refine(
      (v) => v === '' || /^[0-9]{4}$/.test(v),
      'Le code postal doit contenir 4 chiffres.'
    ),
  isDefault: z.boolean(),
})
type AddressFormValues = z.infer<typeof schema>

const FIELDS = [
  'label',
  'fullName',
  'phone',
  'street',
  'city',
  'governorate',
  'postalCode',
] as const

/**
 * Add or edit a delivery address (the server normalises the phone and checks the governorate).
 * Used by the checkout and by the Espace Client.
 */
export function AddressForm({
  address,
  defaultFullName = '',
  defaultPhone = '',
  onSaved,
  onCancel,
}: {
  address?: CustomerAddress
  defaultFullName?: string
  defaultPhone?: string
  onSaved: (address: CustomerAddress) => void
  onCancel?: () => void
}) {
  const queryClient = useQueryClient()
  const governorates = useGovernorates()
  const [formError, setFormError] = useState<string | null>(null)

  const {
    register,
    handleSubmit,
    setError,
    formState: { errors },
  } = useForm<AddressFormValues>({
    resolver: zodResolver(schema),
    defaultValues: {
      label: address?.label ?? '',
      fullName: address?.fullName ?? defaultFullName,
      phone: address?.phone ?? defaultPhone,
      street: address?.street ?? '',
      city: address?.city ?? '',
      governorate: address?.governorate ?? '',
      postalCode: address?.postalCode ?? '',
      isDefault: address?.isDefault ?? false,
    },
  })

  const save = useMutation({
    mutationFn: (v: AddressFormValues) => {
      const input = {
        ...v,
        label: v.label || null,
        postalCode: v.postalCode || null,
      }
      return address
        ? addressesApi.update(address.id, input)
        : addressesApi.create(input)
    },
    onSuccess: async (saved) => {
      await queryClient.invalidateQueries({ queryKey: addressesKey() })
      onSaved(saved)
    },
    onError: (error) =>
      setFormError(applyServerErrors(error, setError, FIELDS)),
  })

  return (
    <form
      onSubmit={handleSubmit((values) => {
        setFormError(null)
        save.mutate(values)
      })}
      noValidate
      className="space-y-4"
      aria-label={address ? 'Modifier l’adresse' : 'Nouvelle adresse'}
    >
      {formError ? <FormAlert>{formError}</FormAlert> : null}
      <div className="grid gap-4 sm:grid-cols-2">
        <TextField
          label="Nom du destinataire"
          autoComplete="name"
          error={errors.fullName?.message}
          {...register('fullName')}
        />
        <TextField
          label="Téléphone"
          autoComplete="tel"
          inputMode="tel"
          placeholder="98 123 456"
          error={errors.phone?.message}
          {...register('phone')}
        />
      </div>
      <TextField
        label="Adresse"
        autoComplete="street-address"
        placeholder="Rue, numéro, immeuble…"
        error={errors.street?.message}
        {...register('street')}
      />
      <div className="grid gap-4 sm:grid-cols-3">
        <TextField
          label="Ville"
          autoComplete="address-level2"
          error={errors.city?.message}
          {...register('city')}
        />
        <SelectField
          label="Gouvernorat"
          error={errors.governorate?.message}
          {...register('governorate')}
        >
          <option value="">Choisir…</option>
          {(governorates.data ?? []).map((g) => (
            <option key={g} value={g}>
              {g}
            </option>
          ))}
        </SelectField>
        <TextField
          label="Code postal (facultatif)"
          inputMode="numeric"
          autoComplete="postal-code"
          error={errors.postalCode?.message}
          {...register('postalCode')}
        />
      </div>
      <TextField
        label="Libellé (facultatif)"
        placeholder="Maison, Bureau…"
        error={errors.label?.message}
        {...register('label')}
      />
      <label className="flex items-center gap-2 text-sm">
        <input
          type="checkbox"
          className="size-4 accent-black"
          {...register('isDefault')}
        />
        Adresse par défaut
      </label>
      <div className="flex flex-wrap gap-3">
        <SubmitButton
          loading={save.isPending}
          loadingText="Enregistrement…"
          className={`${shopButton} w-auto px-8`}
        >
          Enregistrer l’adresse
        </SubmitButton>
        {onCancel ? (
          <Button
            type="button"
            variant="outline"
            className="h-11 rounded-full px-6"
            onClick={onCancel}
          >
            Annuler
          </Button>
        ) : null}
      </div>
    </form>
  )
}

import { useState, type ReactNode } from 'react'
import { Link, useNavigate, useParams } from 'react-router'
import { Controller, useForm, useWatch } from 'react-hook-form'
import { zodResolver } from '@hookform/resolvers/zod'
import {
  ArrowLeft,
  Eye,
  EyeOff,
  House,
  Loader2,
  Package,
  Store,
  Zap,
  type LucideIcon,
} from 'lucide-react'
import { toast } from 'sonner'
import { Button } from '@/components/ui/button'
import { FormAlert } from '@/components/shared/FormAlert'
import { StatusPill } from '@/components/shared/StatusPill'
import { SubmitButton } from '@/components/shared/SubmitButton'
import { TextAreaField } from '@/components/shared/TextAreaField'
import { TextField } from '@/components/shared/TextField'
import { applyServerErrors } from '@/lib/form-errors'
import { cn } from '@/lib/utils'
import {
  useDeliveryMethodMutations,
  useDeliveryMethods,
  type DeliveryMethod,
  type DeliveryType,
} from './delivery-api'
import {
  CARRIER_SUGGESTIONS,
  DELIVERY_TYPES,
  delayText,
  deliveryMethodFormFields,
  deliveryMethodSchema,
  deliveryMethodToForm,
  emptyDeliveryMethodForm,
  formToDeliveryMethodInput,
  parseDays,
  type DeliveryMethodFormValues,
} from './delivery-form'
import { ZonePicker } from './ZonePicker'

const typeIcons: Record<DeliveryType, LucideIcon> = {
  HomeDelivery: House,
  StorePickup: Store,
  RelayPoint: Package,
  Express: Zap,
}

/** /dashboard/delivery/new (create) and /dashboard/delivery/:methodId (edit). */
export function DeliveryMethodFormPage() {
  const { methodId } = useParams()
  const methods = useDeliveryMethods()

  if (methods.isPending) {
    return (
      <p
        role="status"
        className="text-muted-foreground flex items-center justify-center gap-2 py-24 text-sm"
      >
        <Loader2 className="size-4 animate-spin" aria-hidden />
        Chargement…
      </p>
    )
  }

  if (methods.isError) {
    return <NotAvailable message={methods.error.message} />
  }

  const list = methods.data
  if (methodId === undefined) {
    const last = list.reduce((max, m) => Math.max(max, m.sortOrder), -1)
    return (
      <DeliveryMethodEditor
        method={null}
        sortOrder={Math.min(last + 1, 1000)}
      />
    )
  }

  const method = list.find((m) => m.id === Number(methodId))
  if (!method) {
    return <NotAvailable message="Ce mode de livraison est introuvable." />
  }
  // New key = the form starts again from the saved values of this method.
  return (
    <DeliveryMethodEditor
      key={method.id}
      method={method}
      sortOrder={method.sortOrder}
    />
  )
}

function NotAvailable({ message }: { message: string }) {
  return (
    <div className="mx-auto max-w-md space-y-4 py-16 text-center">
      <FormAlert>{message}</FormAlert>
      <Button asChild variant="outline">
        <Link to="/dashboard/delivery">Retour à la livraison</Link>
      </Button>
    </div>
  )
}

function DeliveryMethodEditor({
  method,
  sortOrder,
}: {
  method: DeliveryMethod | null
  sortOrder: number
}) {
  const navigate = useNavigate()
  const { create, update } = useDeliveryMethodMutations()
  const [formError, setFormError] = useState<string | null>(null)
  const isNew = method === null

  const {
    register,
    control,
    handleSubmit,
    setError,
    formState: { errors },
  } = useForm<DeliveryMethodFormValues>({
    resolver: zodResolver(deliveryMethodSchema),
    defaultValues: method
      ? deliveryMethodToForm(method)
      : emptyDeliveryMethodForm,
  })
  const [minDays, maxDays] = useWatch({ control, name: ['minDays', 'maxDays'] })
  const preview = delayText(parseDays(minDays), parseDays(maxDays))

  const saving = create.isPending || update.isPending

  const onSubmit = handleSubmit(async (values) => {
    setFormError(null)
    const input = formToDeliveryMethodInput(values, sortOrder)
    try {
      if (method) {
        await update.mutateAsync({ id: method.id, input })
        toast.success('Mode de livraison modifié.')
      } else {
        await create.mutateAsync(input)
        toast.success('Mode de livraison créé.')
      }
      navigate('/dashboard/delivery')
    } catch (error) {
      setFormError(
        applyServerErrors(error, setError, [...deliveryMethodFormFields])
      )
      window.scrollTo({ top: 0, behavior: 'smooth' })
    }
  })

  return (
    <section className="mx-auto max-w-3xl">
      <Link
        to="/dashboard/delivery"
        className="text-muted-foreground hover:text-foreground mb-3 inline-flex items-center gap-1.5 text-sm"
      >
        <ArrowLeft className="size-4" aria-hidden />
        Livraison
      </Link>
      <div className="mb-6 flex flex-wrap items-center justify-between gap-3">
        <div className="min-w-0">
          <h1 className="truncate text-2xl font-bold tracking-tight md:text-[1.75rem]">
            {isNew ? 'Ajouter une livraison' : method.name}
          </h1>
          <p className="text-muted-foreground text-sm">
            Paramètres de la boutique / Livraison
          </p>
        </div>
        {isNew ? (
          <StatusPill tone="success">Nouvelle méthode</StatusPill>
        ) : null}
      </div>

      <form onSubmit={onSubmit} noValidate>
        <fieldset disabled={saving} className="min-w-0 space-y-6">
          {formError ? <FormAlert>{formError}</FormAlert> : null}

          <Panel number={1} title="Informations générales">
            <TextField
              label="Nom de la méthode"
              placeholder="Livraison à domicile"
              maxLength={100}
              hint="Ce nom sera affiché aux clients lors de la commande."
              error={errors.name?.message}
              {...register('name')}
            />
            <TextAreaField
              label="Description (facultatif)"
              placeholder="Livraison de votre commande directement à votre adresse."
              rows={2}
              maxLength={300}
              error={errors.description?.message}
              {...register('description')}
            />
            <fieldset className="space-y-2">
              <legend className="text-sm font-medium">Type de livraison</legend>
              <div className="grid gap-3 sm:grid-cols-2">
                {DELIVERY_TYPES.map((type) => {
                  const Icon = typeIcons[type.value]
                  return (
                    <label key={type.value} className="group relative block">
                      <input
                        type="radio"
                        value={type.value}
                        className="peer sr-only"
                        {...register('type')}
                      />
                      <span
                        className={cn(
                          'flex h-full cursor-pointer flex-col gap-1 rounded-xl border p-4 transition-colors',
                          'peer-checked:border-primary peer-checked:ring-primary/20 peer-checked:ring-2',
                          'peer-focus-visible:ring-ring/50 hover:bg-muted/50 peer-focus-visible:ring-3'
                        )}
                      >
                        <Icon className="size-5" aria-hidden />
                        <span className="font-semibold">{type.label}</span>
                        <span className="text-muted-foreground text-xs">
                          {type.description}
                        </span>
                      </span>
                    </label>
                  )
                })}
              </div>
              <p className="text-muted-foreground text-xs">
                Pour l’instant, le client indique une adresse pour tous les
                types.
              </p>
            </fieldset>
          </Panel>

          <Panel number={2} title="Transporteur">
            <TextField
              label="Qui assure la livraison ?"
              list="carrier-suggestions"
              maxLength={100}
              hint="Autres possibilités : INTIGO, Aramex, Navex ou un autre transporteur."
              error={errors.carrier?.message}
              {...register('carrier')}
            />
            <datalist id="carrier-suggestions">
              {CARRIER_SUGGESTIONS.map((c) => (
                <option key={c} value={c} />
              ))}
            </datalist>
          </Panel>

          <Panel number={3} title="Tarification">
            <div className="grid gap-4 sm:grid-cols-2">
              <TextField
                label="Frais de livraison (DT)"
                inputMode="decimal"
                placeholder="8,000"
                hint="0 pour une livraison toujours gratuite."
                error={errors.fee?.message}
                {...register('fee')}
              />
              <TextField
                label="Livraison gratuite à partir de (DT)"
                inputMode="decimal"
                placeholder="150,000"
                hint="Laissez vide si aucune livraison gratuite n’est proposée."
                error={errors.freeShippingThreshold?.message}
                {...register('freeShippingThreshold')}
              />
            </div>
          </Panel>

          <Panel
            number={4}
            title="Zones de livraison"
            description="Sélectionnez les régions dans lesquelles cette méthode est disponible."
          >
            <Controller
              control={control}
              name="governorates"
              render={({ field, fieldState }) => (
                <ZonePicker
                  value={field.value}
                  onChange={field.onChange}
                  error={fieldState.error?.message}
                />
              )}
            />
          </Panel>

          <Panel
            number={5}
            title="Délai de livraison"
            description="Facultatif. Laissez les deux champs vides pour ne pas afficher de délai."
          >
            <div className="grid gap-4 sm:grid-cols-2">
              <TextField
                label="Minimum (jours)"
                inputMode="numeric"
                placeholder="2"
                error={errors.minDays?.message}
                {...register('minDays')}
              />
              <TextField
                label="Maximum (jours)"
                inputMode="numeric"
                placeholder="4"
                error={errors.maxDays?.message}
                {...register('maxDays')}
              />
            </div>
            {preview ? (
              <p className="text-muted-foreground text-sm">
                Affiché aux clients :{' '}
                <span className="text-foreground font-medium">{preview}</span>
              </p>
            ) : null}
          </Panel>

          <Panel number={6} title="Statut">
            <Controller
              control={control}
              name="isActive"
              render={({ field }) => (
                <div
                  role="radiogroup"
                  aria-label="Statut"
                  className="grid gap-3 sm:grid-cols-2"
                >
                  <StatusChoice
                    checked={field.value}
                    onSelect={() => field.onChange(true)}
                    icon={Eye}
                    title="Proposé"
                    text="Les clients peuvent choisir cette méthode."
                  />
                  <StatusChoice
                    checked={!field.value}
                    onSelect={() => field.onChange(false)}
                    icon={EyeOff}
                    title="Masqué"
                    text="Invisible dans la boutique, sans être supprimé."
                  />
                </div>
              )}
            />
          </Panel>

          <div className="flex flex-wrap justify-end gap-3 pb-4">
            <Button asChild variant="outline" size="lg">
              <Link to="/dashboard/delivery">Annuler</Link>
            </Button>
            <SubmitButton loading={saving} className="w-auto px-6">
              {isNew ? 'Créer la méthode' : 'Enregistrer'}
            </SubmitButton>
          </div>
        </fieldset>
      </form>
    </section>
  )
}

function StatusChoice({
  checked,
  onSelect,
  icon: Icon,
  title,
  text,
}: {
  checked: boolean
  onSelect: () => void
  icon: LucideIcon
  title: string
  text: string
}) {
  return (
    <label className="block">
      <input
        type="radio"
        name="status"
        className="peer sr-only"
        checked={checked}
        onChange={onSelect}
      />
      <span
        className={cn(
          'flex h-full cursor-pointer items-start gap-3 rounded-xl border p-4 transition-colors',
          'peer-checked:border-primary peer-checked:ring-primary/20 peer-checked:ring-2',
          'peer-focus-visible:ring-ring/50 hover:bg-muted/50 peer-focus-visible:ring-3'
        )}
      >
        <Icon className="mt-0.5 size-5 shrink-0" aria-hidden />
        <span>
          <span className="block font-semibold">{title}</span>
          <span className="text-muted-foreground text-xs">{text}</span>
        </span>
      </span>
    </label>
  )
}

/** A numbered white card of the form, like the mockup's sections. */
function Panel({
  number,
  title,
  description,
  children,
}: {
  number: number
  title: string
  description?: string
  children: ReactNode
}) {
  return (
    <section
      aria-labelledby={`delivery-section-${number}`}
      className="space-y-4 rounded-2xl bg-white p-5 shadow-sm md:p-6"
    >
      <div className="space-y-1">
        <h2
          id={`delivery-section-${number}`}
          className="text-base font-semibold"
        >
          {number}. {title}
        </h2>
        {description ? (
          <p className="text-muted-foreground text-sm">{description}</p>
        ) : null}
      </div>
      {children}
    </section>
  )
}

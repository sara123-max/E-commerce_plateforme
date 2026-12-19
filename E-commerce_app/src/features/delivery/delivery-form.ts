import { z } from 'zod'
import { GOVERNORATES } from '@/lib/governorates'
import { amountToText, parseAmount } from '@/lib/money'
import type {
  DeliveryMethod,
  DeliveryMethodInput,
  DeliveryType,
} from './delivery-api'

export const DELIVERY_TYPES: {
  value: DeliveryType
  label: string
  description: string
}[] = [
  {
    value: 'HomeDelivery',
    label: 'À domicile',
    description: 'Livraison à l’adresse du client',
  },
  {
    value: 'StorePickup',
    label: 'Retrait en magasin',
    description: 'Le client récupère sa commande',
  },
  {
    value: 'RelayPoint',
    label: 'Point relais',
    description: 'Retrait dans un point partenaire',
  },
  {
    value: 'Express',
    label: 'Express',
    description: 'Livraison prioritaire',
  },
]

export const deliveryTypeLabels = Object.fromEntries(
  DELIVERY_TYPES.map((t) => [t.value, t.label])
) as Record<DeliveryType, string>

export const OWN_DELIVERY_SERVICE = 'Mon propre service de livraison'
/** Suggestions of the carrier field (any other name can be typed). */
export const CARRIER_SUGGESTIONS = [
  OWN_DELIVERY_SERVICE,
  'INTIGO',
  'Aramex',
  'Navex',
]

/** Same text as the server (DeliveryMethod.DelayText): "2 à 4 jours", "1 jour", "Le jour même". */
export function delayText(
  minDays: number | null,
  maxDays: number | null
): string | null {
  if (minDays === null || maxDays === null) return null
  if (maxDays === 0) return 'Le jour même'
  const unit = maxDays > 1 ? 'jours' : 'jour'
  return minDays === maxDays
    ? `${maxDays} ${unit}`
    : `${minDays} à ${maxDays} ${unit}`
}

const DAYS_LIMIT = 60
const MAX_AMOUNT = 1_000_000

/** A number of days typed in a field: null when empty, NaN when it is not a whole number 0..60. */
export function parseDays(text: string): number | null {
  const value = text.trim()
  if (value === '') return null
  return /^\d+$/.test(value) && Number(value) <= DAYS_LIMIT
    ? Number(value)
    : Number.NaN
}

export const deliveryMethodSchema = z
  .object({
    name: z
      .string()
      .trim()
      .min(1, 'Le nom est obligatoire.')
      .max(100, 'Le nom est trop long (100 caractères maximum).'),
    description: z
      .string()
      .trim()
      .max(300, 'La description est trop longue (300 caractères maximum).'),
    type: z.enum(['HomeDelivery', 'StorePickup', 'RelayPoint', 'Express']),
    carrier: z
      .string()
      .trim()
      .min(1, 'Indiquez qui assure la livraison.')
      .max(100, 'Le transporteur est trop long (100 caractères maximum).'),
    fee: z.string(),
    freeShippingThreshold: z.string(),
    governorates: z
      .array(z.string())
      .min(1, 'Choisissez au moins un gouvernorat de livraison.'),
    minDays: z.string(),
    maxDays: z.string(),
    isActive: z.boolean(),
  })
  .superRefine((values, ctx) => {
    const issue = (path: string, message: string) =>
      ctx.addIssue({ code: 'custom', path: [path], message })

    const fee = parseAmount(values.fee)
    if (fee === null)
      issue('fee', 'Indiquez les frais (0 pour une livraison gratuite).')
    else if (Number.isNaN(fee))
      issue('fee', 'Montant invalide (exemple : 8,000).')
    else if (fee > MAX_AMOUNT) issue('fee', 'Les frais sont trop élevés.')

    const threshold = parseAmount(values.freeShippingThreshold)
    if (threshold !== null) {
      if (Number.isNaN(threshold))
        issue('freeShippingThreshold', 'Montant invalide (exemple : 150,000).')
      else if (threshold <= 0)
        issue(
          'freeShippingThreshold',
          'Le montant doit être supérieur à 0 (laissez vide sinon).'
        )
      else if (threshold > MAX_AMOUNT)
        issue('freeShippingThreshold', 'Le montant est trop élevé.')
    }

    const min = parseDays(values.minDays)
    const max = parseDays(values.maxDays)
    const daysMessage = `Un nombre de jours entre 0 et ${DAYS_LIMIT}.`
    if (Number.isNaN(min)) issue('minDays', daysMessage)
    if (Number.isNaN(max)) issue('maxDays', daysMessage)
    if (min === null && max !== null && !Number.isNaN(max))
      issue('minDays', 'Indiquez aussi le délai minimum.')
    if (max === null && min !== null && !Number.isNaN(min))
      issue('maxDays', 'Indiquez aussi le délai maximum.')
    if (
      min !== null &&
      max !== null &&
      !Number.isNaN(min) &&
      !Number.isNaN(max) &&
      max < min
    )
      issue('maxDays', 'Le maximum ne peut pas être inférieur au minimum.')
  })

export type DeliveryMethodFormValues = z.infer<typeof deliveryMethodSchema>

/** Server field names that have a field in the form (the others are shown above it). */
export const deliveryMethodFormFields = [
  'name',
  'description',
  'type',
  'carrier',
  'fee',
  'freeShippingThreshold',
  'governorates',
  'minDays',
  'maxDays',
] as const

export const emptyDeliveryMethodForm: DeliveryMethodFormValues = {
  name: '',
  description: '',
  type: 'HomeDelivery',
  carrier: OWN_DELIVERY_SERVICE,
  fee: '',
  freeShippingThreshold: '',
  governorates: [...GOVERNORATES],
  minDays: '',
  maxDays: '',
  isActive: true,
}

export function deliveryMethodToForm(
  method: DeliveryMethod
): DeliveryMethodFormValues {
  return {
    name: method.name,
    description: method.description ?? '',
    type: method.type,
    carrier: method.carrier,
    fee: amountToText(method.fee),
    freeShippingThreshold: amountToText(method.freeShippingThreshold),
    governorates: [...method.governorates],
    minDays: method.minDays === null ? '' : String(method.minDays),
    maxDays: method.maxDays === null ? '' : String(method.maxDays),
    isActive: method.isActive,
  }
}

/** The values to send; the order in the list is kept (or chosen) by the caller. */
export function formToDeliveryMethodInput(
  values: DeliveryMethodFormValues,
  sortOrder: number
): DeliveryMethodInput {
  return {
    name: values.name,
    description: values.description || null,
    type: values.type,
    carrier: values.carrier,
    fee: parseAmount(values.fee) ?? 0,
    freeShippingThreshold: parseAmount(values.freeShippingThreshold),
    // In the official order, like the server stores them.
    governorates: GOVERNORATES.filter((g) => values.governorates.includes(g)),
    minDays: parseDays(values.minDays),
    maxDays: parseDays(values.maxDays),
    isActive: values.isActive,
    sortOrder,
  }
}

import { z } from 'zod'
import { amountToText, parseAmount } from '@/lib/money'
import type {
  CreateProductInput,
  ProductDetails,
  UpdateProductInput,
} from './products-api'

/** Same limits as the server (Product entity): checked here only to help the merchant. */
export const productSchema = z
  .object({
    name: z
      .string()
      .trim()
      .min(1, 'Le nom du produit est obligatoire.')
      .max(200, 'Le nom est trop long (200 caractères maximum).'),
    sku: z
      .string()
      .trim()
      .min(1, 'La référence (SKU) est obligatoire.')
      .max(64, 'La référence est trop longue (64 caractères maximum).')
      .regex(
        /^[A-Za-z0-9][A-Za-z0-9._-]*$/,
        'La référence ne peut contenir que des lettres, chiffres, points, tirets et tirets bas.'
      ),
    shortDescription: z
      .string()
      .max(
        500,
        'La description courte est trop longue (500 caractères maximum).'
      ),
    description: z
      .string()
      .max(
        10_000,
        'La description est trop longue (10 000 caractères maximum).'
      ),
    // Amounts and quantities are typed as text ("89,900") and converted on submit.
    price: z.string(),
    promoPrice: z.string(),
    costPrice: z.string(),
    /** Only on creation; afterwards the stock changes through stock movements. */
    initialStock: z.string(),
    lowStockThreshold: z.string(),
    /** "" = no category. */
    categoryId: z.string(),
    status: z.enum(['Active', 'Inactive']),
  })
  .superRefine((values, ctx) => {
    const issue = (path: string, message: string) =>
      ctx.addIssue({ code: 'custom', path: [path], message })
    const invalidAmount = 'Montant invalide (exemple : 89,900).'

    const price = parseAmount(values.price)
    if (price === null) issue('price', 'Le prix est obligatoire.')
    else if (Number.isNaN(price)) issue('price', invalidAmount)
    else if (price <= 0) issue('price', 'Le prix doit être supérieur à 0.')

    const promo = parseAmount(values.promoPrice)
    if (promo !== null) {
      if (Number.isNaN(promo)) issue('promoPrice', invalidAmount)
      else if (promo <= 0)
        issue('promoPrice', 'Le prix promotionnel doit être supérieur à 0.')
      else if (price !== null && !Number.isNaN(price) && promo > price)
        issue(
          'promoPrice',
          'Le prix promotionnel ne peut pas dépasser le prix.'
        )
    }

    if (Number.isNaN(parseAmount(values.costPrice))) {
      issue('costPrice', invalidAmount)
    }

    const stock = values.initialStock.trim()
    if (stock !== '' && (!/^\d+$/.test(stock) || Number(stock) > 1_000_000)) {
      issue(
        'initialStock',
        'Le stock initial doit être un nombre entier entre 0 et 1 000 000.'
      )
    }

    if (!/^\d+$/.test(values.lowStockThreshold.trim())) {
      issue(
        'lowStockThreshold',
        "Le seuil d'alerte doit être un nombre entier (0 ou plus)."
      )
    }
  })

export type ProductFormValues = z.infer<typeof productSchema>

/** Every field name, used to show the server's messages under the right field. */
export const productFormFields = [
  'name',
  'sku',
  'shortDescription',
  'description',
  'price',
  'promoPrice',
  'costPrice',
  'initialStock',
  'lowStockThreshold',
  'categoryId',
  'status',
] as const satisfies readonly (keyof ProductFormValues)[]

export const emptyProductForm: ProductFormValues = {
  name: '',
  sku: '',
  shortDescription: '',
  description: '',
  price: '',
  promoPrice: '',
  costPrice: '',
  initialStock: '0',
  lowStockThreshold: '5',
  categoryId: '',
  status: 'Active',
}

export function productToForm(product: ProductDetails): ProductFormValues {
  return {
    name: product.name,
    sku: product.sku,
    shortDescription: product.shortDescription ?? '',
    description: product.description ?? '',
    price: amountToText(product.price),
    promoPrice: amountToText(product.promoPrice),
    costPrice: amountToText(product.costPrice),
    initialStock: String(product.stockQuantity),
    lowStockThreshold: String(product.lowStockThreshold),
    categoryId: product.categoryId === null ? '' : String(product.categoryId),
    status: product.status,
  }
}

const text = (value: string) => (value.trim() === '' ? null : value.trim())

export function formToUpdateInput(
  values: ProductFormValues
): UpdateProductInput {
  return {
    name: values.name.trim(),
    sku: values.sku.trim(),
    shortDescription: text(values.shortDescription),
    description: text(values.description),
    price: parseAmount(values.price) ?? 0,
    promoPrice: parseAmount(values.promoPrice),
    costPrice: parseAmount(values.costPrice),
    lowStockThreshold: Number(values.lowStockThreshold.trim()),
    categoryId: values.categoryId === '' ? null : Number(values.categoryId),
    status: values.status,
  }
}

export function formToCreateInput(
  values: ProductFormValues
): CreateProductInput {
  return {
    ...formToUpdateInput(values),
    initialStock: Number(values.initialStock.trim() || '0'),
  }
}

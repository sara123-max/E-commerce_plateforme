import { useMemo, useState, type ReactNode } from 'react'
import { Link, useNavigate, useParams } from 'react-router'
import { useForm } from 'react-hook-form'
import { zodResolver } from '@hookform/resolvers/zod'
import { ArrowLeft, Loader2, Save, Trash2 } from 'lucide-react'
import { toast } from 'sonner'
import { Button } from '@/components/ui/button'
import { FormAlert } from '@/components/shared/FormAlert'
import { TextField } from '@/components/shared/TextField'
import { TextAreaField } from '@/components/shared/TextAreaField'
import { SelectField } from '@/components/shared/SelectField'
import { StatusPill } from '@/components/shared/StatusPill'
import { ConfirmDialog } from '@/components/shared/ConfirmDialog'
import { useCan } from '@/features/auth/session/use-can'
import { ApiError } from '@/lib/api-client'
import { applyServerErrors } from '@/lib/form-errors'
import { Permissions } from '@/lib/permissions'
import { useCategories, type Category } from '../categories/categories-api'
import {
  buildCategoryTree,
  flattenCategoryTree,
} from '../categories/category-tree'
import {
  useProduct,
  useProductMutations,
  type ProductDetails,
} from './products-api'
import {
  emptyProductForm,
  formToCreateInput,
  formToUpdateInput,
  productFormFields,
  productSchema,
  productToForm,
  type ProductFormValues,
} from './product-form'
import { ProductPhotos } from './ProductPhotos'
import {
  ProductStockHistory,
  StockMovementButton,
} from '../stock/ProductStockHistory'
import { ProductVariants } from './ProductVariants'
import {
  statusLabels,
  stockLevelLabels,
  stockLevelTones,
} from './product-labels'

/** /dashboard/products/new (create) and /dashboard/products/:productId (view / edit). */
export function ProductFormPage() {
  const { productId } = useParams()
  return productId === undefined ? (
    <ProductEditor product={null} />
  ) : (
    <ExistingProduct id={Number(productId)} />
  )
}

function ExistingProduct({ id }: { id: number }) {
  const product = useProduct(id)

  if (product.isPending) {
    return (
      <p
        role="status"
        className="text-muted-foreground flex items-center justify-center gap-2 py-24 text-sm"
      >
        <Loader2 className="size-4 animate-spin" aria-hidden />
        Chargement du produit…
      </p>
    )
  }

  if (product.isError) {
    const notFound =
      product.error instanceof ApiError && product.error.status === 404
    return (
      <div className="mx-auto max-w-md space-y-4 py-16 text-center">
        <FormAlert>
          {notFound ? 'Ce produit est introuvable.' : product.error.message}
        </FormAlert>
        <Button asChild variant="outline">
          <Link to="/dashboard/products">Retour aux produits</Link>
        </Button>
      </div>
    )
  }

  // New key = the form starts again from the saved values of this product.
  return <ProductEditor key={product.data.id} product={product.data} />
}

function ProductEditor({ product }: { product: ProductDetails | null }) {
  const categories = useCategories()

  // The category list must be there before the form starts: a <select> cannot show a
  // value whose option does not exist yet.
  if (categories.isPending) {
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

  return (
    <ProductEditorForm product={product} categories={categories.data ?? []} />
  )
}

function ProductEditorForm({
  product,
  categories,
}: {
  product: ProductDetails | null
  categories: Category[]
}) {
  const navigate = useNavigate()
  const canWrite = useCan(Permissions.ProductsWrite)
  const { create, update, remove } = useProductMutations()
  const [formError, setFormError] = useState<string | null>(null)
  const [confirmDelete, setConfirmDelete] = useState(false)
  const isNew = product === null

  const categoryOptions = useMemo(
    () => flattenCategoryTree(buildCategoryTree(categories)),
    [categories]
  )

  const {
    register,
    handleSubmit,
    setError,
    reset,
    formState: { errors, isDirty },
  } = useForm<ProductFormValues>({
    resolver: zodResolver(productSchema),
    defaultValues: product ? productToForm(product) : emptyProductForm,
  })

  const saving = create.isPending || update.isPending

  const onSubmit = handleSubmit(async (values) => {
    setFormError(null)
    try {
      if (isNew) {
        const created = await create.mutateAsync(formToCreateInput(values))
        toast.success('Produit créé.')
        navigate(`/dashboard/products/${created.id}`, { replace: true })
      } else {
        const saved = await update.mutateAsync({
          id: product.id,
          input: formToUpdateInput(values),
        })
        reset(productToForm(saved))
        toast.success('Modifications enregistrées.')
      }
    } catch (error) {
      setFormError(applyServerErrors(error, setError, productFormFields))
    }
  })

  async function deleteProduct() {
    if (!product) return
    try {
      await remove.mutateAsync(product.id)
      toast.success(`« ${product.name} » a été supprimé.`)
      navigate('/dashboard/products', { replace: true })
    } catch (error) {
      setConfirmDelete(false)
      toast.error(
        error instanceof Error ? error.message : 'Suppression impossible.'
      )
    }
  }

  const title = isNew ? 'Nouveau produit' : product.name
  const hasVariants = (product?.variants.length ?? 0) > 0

  return (
    <section>
      <Link
        to="/dashboard/products"
        className="text-muted-foreground hover:text-foreground mb-3 inline-flex items-center gap-1.5 text-sm"
      >
        <ArrowLeft className="size-4" aria-hidden />
        Produits
      </Link>
      <div className="mb-6 flex flex-wrap items-center justify-between gap-4">
        <h1 className="min-w-0 truncate text-2xl font-bold tracking-tight md:text-[1.75rem]">
          {title}
        </h1>
        {canWrite ? (
          <div className="flex gap-2">
            {!isNew ? (
              <Button
                variant="outline"
                size="lg"
                className="hover:text-destructive"
                onClick={() => setConfirmDelete(true)}
              >
                <Trash2 aria-hidden />
                Supprimer
              </Button>
            ) : null}
            <Button
              type="submit"
              form="product-form"
              size="lg"
              className="px-4"
              disabled={saving || (!isNew && !isDirty)}
              aria-busy={saving || undefined}
            >
              {saving ? (
                <Loader2 className="animate-spin" aria-hidden />
              ) : (
                <Save aria-hidden />
              )}
              {isNew ? 'Créer le produit' : 'Enregistrer'}
            </Button>
          </div>
        ) : null}
      </div>

      <form id="product-form" onSubmit={onSubmit} noValidate>
        {/* A disabled fieldset makes the whole form read-only for roles that cannot edit products. */}
        <fieldset disabled={!canWrite || saving} className="min-w-0">
          {formError ? (
            <div className="mb-4">
              <FormAlert>{formError}</FormAlert>
            </div>
          ) : null}

          <div className="grid gap-6 lg:grid-cols-3">
            <div className="space-y-6 lg:col-span-2">
              <Panel title="Informations générales">
                <TextField
                  label="Nom du produit"
                  maxLength={200}
                  error={errors.name?.message}
                  {...register('name')}
                />
                <TextField
                  label="Référence (SKU)"
                  maxLength={64}
                  hint="Unique dans votre boutique. Lettres, chiffres, points et tirets ; enregistrée en majuscules."
                  error={errors.sku?.message}
                  {...register('sku')}
                />
                <TextAreaField
                  label="Description courte"
                  rows={2}
                  maxLength={500}
                  hint="Affichée sous le nom dans les listes de la boutique."
                  error={errors.shortDescription?.message}
                  {...register('shortDescription')}
                />
                <TextAreaField
                  label="Description"
                  rows={6}
                  maxLength={10_000}
                  error={errors.description?.message}
                  {...register('description')}
                />
              </Panel>

              <Panel
                title="Prix"
                description="En dinars tunisiens, jusqu'à 3 décimales (exemple : 89,900)."
              >
                <div className="grid gap-4 sm:grid-cols-2">
                  <TextField
                    label="Prix de vente (DT)"
                    inputMode="decimal"
                    error={errors.price?.message}
                    {...register('price')}
                  />
                  <TextField
                    label="Prix promotionnel (DT)"
                    inputMode="decimal"
                    hint="Facultatif. Ne peut pas dépasser le prix de vente."
                    error={errors.promoPrice?.message}
                    {...register('promoPrice')}
                  />
                  {canWrite ? (
                    <TextField
                      label="Coût d'achat (DT)"
                      inputMode="decimal"
                      hint="Facultatif. Visible seulement par les rôles qui modifient les produits."
                      error={errors.costPrice?.message}
                      {...register('costPrice')}
                    />
                  ) : null}
                </div>
              </Panel>
            </div>

            <div className="space-y-6">
              <Panel title="Organisation">
                <SelectField
                  label="Statut"
                  hint="Un produit inactif n'est pas visible dans la boutique."
                  error={errors.status?.message}
                  {...register('status')}
                >
                  <option value="Active">{statusLabels.Active}</option>
                  <option value="Inactive">{statusLabels.Inactive}</option>
                </SelectField>
                <SelectField
                  label="Catégorie"
                  error={errors.categoryId?.message}
                  {...register('categoryId')}
                >
                  <option value="">Aucune catégorie</option>
                  {categoryOptions.map((node) => (
                    <option key={node.id} value={node.id}>
                      {'\u00a0\u00a0'.repeat(node.depth)}
                      {node.depth > 0 ? '└ ' : ''}
                      {node.name}
                    </option>
                  ))}
                </SelectField>
              </Panel>

              <Panel title="Stock">
                {isNew ? (
                  <TextField
                    label="Stock initial"
                    inputMode="numeric"
                    hint="Enregistré comme premier mouvement de stock."
                    error={errors.initialStock?.message}
                    {...register('initialStock')}
                  />
                ) : (
                  <div className="space-y-1.5">
                    <p className="text-sm font-medium">Stock actuel</p>
                    <div className="flex items-center gap-2">
                      <span className="text-2xl font-bold tabular-nums">
                        {product.stockQuantity}
                      </span>
                      <StatusPill tone={stockLevelTones[product.stockLevel]}>
                        {stockLevelLabels[product.stockLevel]}
                      </StatusPill>
                    </div>
                    <p className="text-muted-foreground text-sm">
                      {hasVariants ? 'Somme du stock de ses variantes. ' : ''}
                      Le stock change uniquement par des mouvements de stock
                      (entrées, sorties, inventaires).
                    </p>
                    <StockMovementButton
                      productId={product.id}
                      className="mt-2 w-full"
                    />
                  </div>
                )}
                <TextField
                  label="Seuil d'alerte"
                  inputMode="numeric"
                  hint="Le produit passe en « Stock faible » à ce niveau ou en dessous."
                  error={errors.lowStockThreshold?.message}
                  {...register('lowStockThreshold')}
                />
              </Panel>
            </div>
          </div>
        </fieldset>
      </form>

      {/* Photos and variants belong to a saved product: they get their own requests. */}
      {product ? (
        <div className="mt-6 space-y-6">
          <ProductPhotos product={product} canWrite={canWrite} />
          <ProductVariants product={product} canWrite={canWrite} />
          <ProductStockHistory product={product} />
        </div>
      ) : canWrite ? (
        <p className="text-muted-foreground mt-6 rounded-2xl border border-dashed p-5 text-center text-sm">
          Créez le produit pour ajouter ensuite ses photos et ses variantes.
        </p>
      ) : null}

      {product ? (
        <ConfirmDialog
          open={confirmDelete}
          onOpenChange={setConfirmDelete}
          title="Supprimer le produit ?"
          description={`« ${product.name} » sera supprimé définitivement, avec ses variantes, ses photos et son historique de stock.`}
          confirmLabel="Supprimer"
          destructive
          pending={remove.isPending}
          onConfirm={deleteProduct}
        />
      ) : null}
    </section>
  )
}

/** A white card of the form (Figma cards: rounded, light shadow). */
function Panel({
  title,
  description,
  children,
}: {
  title: string
  description?: string
  children: ReactNode
}) {
  return (
    <div className="space-y-4 rounded-2xl bg-white p-5 shadow-sm md:p-6">
      <div className="space-y-1">
        <h2 className="text-base font-semibold">{title}</h2>
        {description ? (
          <p className="text-muted-foreground text-sm">{description}</p>
        ) : null}
      </div>
      {children}
    </div>
  )
}

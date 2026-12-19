import { useMemo, useState } from 'react'
import { useForm } from 'react-hook-form'
import { zodResolver } from '@hookform/resolvers/zod'
import { toast } from 'sonner'
import { z } from 'zod'
import { Button } from '@/components/ui/button'
import {
  Dialog,
  DialogContent,
  DialogDescription,
  DialogFooter,
  DialogHeader,
  DialogTitle,
} from '@/components/ui/dialog'
import { TextField } from '@/components/shared/TextField'
import { SelectField } from '@/components/shared/SelectField'
import { FormAlert } from '@/components/shared/FormAlert'
import { SubmitButton } from '@/components/shared/SubmitButton'
import { applyServerErrors } from '@/lib/form-errors'
import { useCategoryMutations, type Category } from './categories-api'
import {
  buildCategoryTree,
  flattenCategoryTree,
  MAX_CATEGORY_DEPTH,
  selfAndDescendantIds,
} from './category-tree'

const schema = z.object({
  name: z
    .string()
    .trim()
    .min(1, 'Le nom de la catégorie est obligatoire.')
    .max(100, 'Le nom de la catégorie est trop long (100 caractères maximum).'),
  /** "" = top-level category (a <select> only holds text). */
  parentId: z.string(),
})

type CategoryForm = z.infer<typeof schema>

export type CategoryDialogState =
  | { mode: 'create'; parentId: number | null }
  | { mode: 'edit'; category: Category }

/**
 * Create or edit a category: its name and where it sits in the tree. When editing, the category
 * itself and its sub-categories are not offered as parent (the server refuses it too).
 */
export function CategoryFormDialog({
  state,
  categories,
  onClose,
}: {
  state: CategoryDialogState | null
  categories: Category[]
  onClose: () => void
}) {
  return (
    <Dialog open={state !== null} onOpenChange={(open) => !open && onClose()}>
      <DialogContent>
        {state ? (
          // New key = fresh form each time the dialog opens.
          <CategoryFormBody
            key={state.mode === 'edit' ? `edit-${state.category.id}` : 'create'}
            state={state}
            categories={categories}
            onClose={onClose}
          />
        ) : null}
      </DialogContent>
    </Dialog>
  )
}

function CategoryFormBody({
  state,
  categories,
  onClose,
}: {
  state: CategoryDialogState
  categories: Category[]
  onClose: () => void
}) {
  const { create, update } = useCategoryMutations()
  const [formError, setFormError] = useState<string | null>(null)
  const editing = state.mode === 'edit' ? state.category : null
  const initialParentId =
    state.mode === 'edit' ? state.category.parentId : state.parentId

  const parentOptions = useMemo(() => {
    const excluded = editing
      ? selfAndDescendantIds(categories, editing.id)
      : new Set<number>()
    return flattenCategoryTree(buildCategoryTree(categories)).filter(
      // A parent at the last level could not receive a sub-category.
      (node) => !excluded.has(node.id) && node.depth < MAX_CATEGORY_DEPTH - 1
    )
  }, [categories, editing])

  const {
    register,
    handleSubmit,
    setError,
    formState: { errors },
  } = useForm<CategoryForm>({
    resolver: zodResolver(schema),
    defaultValues: {
      name: editing?.name ?? '',
      parentId: initialParentId === null ? '' : String(initialParentId),
    },
  })

  const mutation = editing ? update : create

  const onSubmit = handleSubmit(async (values) => {
    setFormError(null)
    const input = {
      name: values.name,
      parentId: values.parentId === '' ? null : Number(values.parentId),
    }
    try {
      if (editing) {
        await update.mutateAsync({ id: editing.id, input })
        toast.success('Catégorie modifiée.')
      } else {
        await create.mutateAsync(input)
        toast.success('Catégorie créée.')
      }
      onClose()
    } catch (error) {
      setFormError(applyServerErrors(error, setError, ['name', 'parentId']))
    }
  })

  return (
    <>
      <DialogHeader>
        <DialogTitle>
          {editing ? 'Modifier la catégorie' : 'Nouvelle catégorie'}
        </DialogTitle>
        <DialogDescription>
          Les catégories regroupent vos produits dans la boutique (par exemple
          Femme › Robes).
        </DialogDescription>
      </DialogHeader>
      <form onSubmit={onSubmit} noValidate className="space-y-4">
        {formError ? <FormAlert>{formError}</FormAlert> : null}
        <TextField
          label="Nom"
          autoFocus
          maxLength={100}
          error={errors.name?.message}
          {...register('name')}
        />
        <SelectField
          label="Catégorie parente"
          error={errors.parentId?.message}
          {...register('parentId')}
        >
          <option value="">Aucune (catégorie principale)</option>
          {parentOptions.map((node) => (
            <option key={node.id} value={node.id}>
              {'\u00a0\u00a0'.repeat(node.depth)}
              {node.depth > 0 ? '└ ' : ''}
              {node.name}
            </option>
          ))}
        </SelectField>
        <DialogFooter className="pt-2">
          <Button
            type="button"
            variant="outline"
            size="lg"
            onClick={onClose}
            disabled={mutation.isPending}
          >
            Annuler
          </Button>
          <SubmitButton loading={mutation.isPending} className="w-auto px-4">
            {editing ? 'Enregistrer' : 'Créer la catégorie'}
          </SubmitButton>
        </DialogFooter>
      </form>
    </>
  )
}

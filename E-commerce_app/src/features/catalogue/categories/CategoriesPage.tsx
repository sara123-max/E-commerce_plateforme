import { useMemo, useState } from 'react'
import {
  CornerDownRight,
  FolderTree,
  Loader2,
  Pencil,
  Plus,
  Trash2,
} from 'lucide-react'
import { toast } from 'sonner'
import { Button } from '@/components/ui/button'
import { FormAlert } from '@/components/shared/FormAlert'
import { PageHeader } from '@/components/shared/PageHeader'
import { ConfirmDialog } from '@/components/shared/ConfirmDialog'
import { useCan } from '@/features/auth/session/use-can'
import { Permissions } from '@/lib/permissions'
import { cn } from '@/lib/utils'
import {
  useCategories,
  useCategoryMutations,
  type Category,
} from './categories-api'
import {
  buildCategoryTree,
  flattenCategoryTree,
  MAX_CATEGORY_DEPTH,
} from './category-tree'
import {
  CategoryFormDialog,
  type CategoryDialogState,
} from './CategoryFormDialog'

/** Categories of the shop as a tree (US-014): create, rename, move, delete. */
export function CategoriesPage() {
  const canWrite = useCan(Permissions.CategoriesWrite)
  const categories = useCategories()
  const { remove } = useCategoryMutations()
  const [dialog, setDialog] = useState<CategoryDialogState | null>(null)
  const [toDelete, setToDelete] = useState<Category | null>(null)

  const rows = useMemo(
    () => flattenCategoryTree(buildCategoryTree(categories.data ?? [])),
    [categories.data]
  )

  function askDelete(category: Category) {
    if (category.childCount > 0 || category.productCount > 0) {
      toast.error(
        `« ${category.name} » n'est pas vide : déplacez ou supprimez d'abord ses sous-catégories et ses produits.`
      )
      return
    }
    setToDelete(category)
  }

  async function confirmDelete() {
    if (!toDelete) return
    try {
      await remove.mutateAsync(toDelete.id)
      toast.success('Catégorie supprimée.')
    } catch (error) {
      toast.error(
        error instanceof Error ? error.message : 'Suppression impossible.'
      )
    } finally {
      setToDelete(null)
    }
  }

  const count = categories.data?.length ?? 0

  return (
    <section>
      <PageHeader
        title="Catégories"
        description={
          categories.data
            ? count === 0
              ? 'Organisez votre catalogue en catégories et sous-catégories.'
              : `${count} catégorie${count > 1 ? 's' : ''}`
            : undefined
        }
        actions={
          canWrite ? (
            <Button
              size="lg"
              className="px-4"
              onClick={() => setDialog({ mode: 'create', parentId: null })}
            >
              <Plus aria-hidden />
              Nouvelle catégorie
            </Button>
          ) : null
        }
      />

      <div className="rounded-2xl bg-white p-4 shadow-sm md:p-6">
        {categories.isPending ? (
          <p
            role="status"
            className="text-muted-foreground flex items-center justify-center gap-2 py-12 text-sm"
          >
            <Loader2 className="size-4 animate-spin" aria-hidden />
            Chargement des catégories…
          </p>
        ) : categories.isError ? (
          <div className="space-y-3">
            <FormAlert>{categories.error.message}</FormAlert>
            <Button variant="outline" onClick={() => categories.refetch()}>
              Réessayer
            </Button>
          </div>
        ) : rows.length === 0 ? (
          <div className="flex flex-col items-center gap-3 py-12 text-center">
            <span className="bg-primary/10 text-primary flex size-14 items-center justify-center rounded-2xl">
              <FolderTree className="size-7" aria-hidden />
            </span>
            <p className="font-semibold">Aucune catégorie pour l'instant</p>
            <p className="text-muted-foreground max-w-sm text-sm">
              Créez par exemple « Femme », puis des sous-catégories comme «
              Robes » ou « Chaussures ».
            </p>
          </div>
        ) : (
          <div className="overflow-x-auto">
            <table className="w-full text-sm">
              <thead>
                <tr className="text-muted-foreground border-b text-left">
                  <th scope="col" className="pb-3 font-medium">
                    Nom
                  </th>
                  <th scope="col" className="pb-3 text-center font-medium">
                    Produits
                  </th>
                  <th
                    scope="col"
                    className="hidden pb-3 text-center font-medium sm:table-cell"
                  >
                    Sous-catégories
                  </th>
                  {canWrite ? (
                    <th scope="col" className="pb-3 text-right font-medium">
                      <span className="sr-only">Actions</span>
                    </th>
                  ) : null}
                </tr>
              </thead>
              <tbody>
                {rows.map((node) => (
                  <tr key={node.id} className="border-b last:border-b-0">
                    <td className="py-3">
                      <div
                        className="flex items-center gap-2"
                        style={{ paddingLeft: `${node.depth * 1.5}rem` }}
                      >
                        {node.depth > 0 ? (
                          <CornerDownRight
                            className="text-muted-foreground size-4 shrink-0"
                            aria-hidden
                          />
                        ) : null}
                        <span
                          className={cn(
                            'truncate',
                            node.depth === 0 && 'font-semibold'
                          )}
                        >
                          {node.name}
                        </span>
                      </div>
                    </td>
                    <td className="py-3 text-center tabular-nums">
                      {node.productCount}
                    </td>
                    <td className="hidden py-3 text-center tabular-nums sm:table-cell">
                      {node.childCount}
                    </td>
                    {canWrite ? (
                      <td className="py-3">
                        <div className="flex justify-end gap-1">
                          {node.depth < MAX_CATEGORY_DEPTH - 1 ? (
                            <Button
                              variant="ghost"
                              size="icon"
                              aria-label={`Ajouter une sous-catégorie à ${node.name}`}
                              title="Ajouter une sous-catégorie"
                              onClick={() =>
                                setDialog({ mode: 'create', parentId: node.id })
                              }
                            >
                              <Plus aria-hidden />
                            </Button>
                          ) : null}
                          <Button
                            variant="ghost"
                            size="icon"
                            aria-label={`Modifier ${node.name}`}
                            title="Modifier"
                            onClick={() =>
                              setDialog({ mode: 'edit', category: node })
                            }
                          >
                            <Pencil aria-hidden />
                          </Button>
                          <Button
                            variant="ghost"
                            size="icon"
                            className="hover:text-destructive"
                            aria-label={`Supprimer ${node.name}`}
                            title="Supprimer"
                            onClick={() => askDelete(node)}
                          >
                            <Trash2 aria-hidden />
                          </Button>
                        </div>
                      </td>
                    ) : null}
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        )}
      </div>

      <CategoryFormDialog
        state={dialog}
        categories={categories.data ?? []}
        onClose={() => setDialog(null)}
      />
      <ConfirmDialog
        open={toDelete !== null}
        onOpenChange={(open) => !open && setToDelete(null)}
        title="Supprimer la catégorie ?"
        description={
          toDelete ? `« ${toDelete.name} » sera supprimée définitivement.` : ''
        }
        confirmLabel="Supprimer"
        destructive
        pending={remove.isPending}
        onConfirm={confirmDelete}
      />
    </section>
  )
}

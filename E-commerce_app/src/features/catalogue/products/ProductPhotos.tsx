import { useRef, useState, type DragEvent, type ReactNode } from 'react'
import {
  ChevronLeft,
  ChevronRight,
  ImagePlus,
  Loader2,
  Star,
  Trash2,
} from 'lucide-react'
import { toast } from 'sonner'
import { Button } from '@/components/ui/button'
import { ConfirmDialog } from '@/components/shared/ConfirmDialog'
import { mediaUrl } from '@/lib/media'
import { cn } from '@/lib/utils'
import type { ProductDetails, ProductImage } from './products-api'
import { IMAGE_RULES, imageFileProblem, useImageMutations } from './images-api'

const errorMessage = (error: unknown) =>
  error instanceof Error ? error.message : 'Une erreur inattendue est survenue.'

/**
 * Photo gallery of a product (US-018): add (button or drag and drop), choose the main photo,
 * change the order, delete. The server resizes each photo and makes its thumbnail.
 */
export function ProductPhotos({
  product,
  canWrite,
}: {
  product: ProductDetails
  canWrite: boolean
}) {
  const images = [...product.images].sort(
    (a, b) => a.sortOrder - b.sortOrder || a.id - b.id
  )
  const { upload, setPrimary, reorder, remove, refresh } = useImageMutations(
    product.id
  )
  const inputRef = useRef<HTMLInputElement>(null)
  const [progress, setProgress] = useState<{
    done: number
    total: number
  } | null>(null)
  const [dragOver, setDragOver] = useState(false)
  const [toDelete, setToDelete] = useState<ProductImage | null>(null)
  const busy =
    progress !== null ||
    setPrimary.isPending ||
    reorder.isPending ||
    remove.isPending

  async function addFiles(files: File[]) {
    const room = IMAGE_RULES.maxImages - images.length
    if (room <= 0) {
      toast.error(
        `Ce produit a déjà ${IMAGE_RULES.maxImages} photos (maximum). Supprimez-en une pour en ajouter une autre.`
      )
      return
    }

    let accepted = files.filter((file) => {
      const problem = imageFileProblem(file)
      if (problem) toast.error(problem)
      return problem === null
    })
    if (accepted.length > room) {
      toast.error(
        `Vous pouvez encore ajouter ${room} photo${room > 1 ? 's' : ''} : les autres n'ont pas été envoyées.`
      )
      accepted = accepted.slice(0, room)
    }
    if (accepted.length === 0) return

    // One after the other: the server keeps the order and the 10-photo limit stays exact.
    let added = 0
    setProgress({ done: 0, total: accepted.length })
    for (const [index, file] of accepted.entries()) {
      try {
        await upload.mutateAsync(file)
        added++
      } catch (error) {
        toast.error(`« ${file.name} » : ${errorMessage(error)}`)
      }
      setProgress({ done: index + 1, total: accepted.length })
    }
    await refresh()
    setProgress(null)
    if (added > 0) {
      toast.success(
        added === 1 ? 'Photo ajoutée.' : `${added} photos ajoutées.`
      )
    }
  }

  function move(index: number, offset: -1 | 1) {
    const ids = images.map((image) => image.id)
    ;[ids[index], ids[index + offset]] = [ids[index + offset], ids[index]]
    reorder.mutate(ids, {
      onError: (error) => toast.error(errorMessage(error)),
    })
  }

  function onDrop(event: DragEvent) {
    event.preventDefault()
    setDragOver(false)
    if (canWrite && !busy) void addFiles([...event.dataTransfer.files])
  }

  async function confirmDelete() {
    if (!toDelete) return
    try {
      await remove.mutateAsync(toDelete.id)
      toast.success('Photo supprimée.')
    } catch (error) {
      toast.error(errorMessage(error))
    } finally {
      setToDelete(null)
    }
  }

  return (
    <div
      className={cn(
        'space-y-4 rounded-2xl bg-white p-5 shadow-sm transition-shadow md:p-6',
        dragOver && 'ring-primary ring-2'
      )}
      onDragOver={(event) => {
        if (!canWrite) return
        event.preventDefault()
        setDragOver(true)
      }}
      onDragLeave={() => setDragOver(false)}
      onDrop={onDrop}
    >
      <div className="flex flex-wrap items-start justify-between gap-3">
        <div className="space-y-1">
          <h2 className="text-base font-semibold">Photos</h2>
          <p className="text-muted-foreground text-sm">
            {images.length} / {IMAGE_RULES.maxImages} · JPG ou PNG, 5 Mo
            maximum. La photo principale s'affiche dans les listes.
          </p>
        </div>
        {progress ? (
          <p
            role="status"
            className="text-muted-foreground flex items-center gap-2 text-sm"
          >
            <Loader2 className="size-4 animate-spin" aria-hidden />
            Envoi {Math.min(progress.done + 1, progress.total)} /{' '}
            {progress.total}…
          </p>
        ) : null}
      </div>

      <input
        ref={inputRef}
        type="file"
        accept={IMAGE_RULES.types.join(',')}
        multiple
        className="sr-only"
        tabIndex={-1}
        aria-hidden
        onChange={(event) => {
          const files = [...(event.target.files ?? [])]
          event.target.value = '' // the same file can be chosen again
          void addFiles(files)
        }}
        data-testid="photo-input"
      />

      {images.length === 0 && !canWrite ? (
        <p className="text-muted-foreground py-6 text-center text-sm">
          Aucune photo.
        </p>
      ) : (
        <ul className="grid grid-cols-2 gap-3 sm:grid-cols-3 xl:grid-cols-5">
          {images.map((image, index) => (
            <li
              key={image.id}
              className="group bg-muted relative aspect-square overflow-hidden rounded-xl border"
            >
              <img
                src={mediaUrl(image.thumbnailUrl)}
                alt={`Photo ${index + 1} : ${image.fileName}`}
                loading="lazy"
                className="size-full object-cover"
              />
              {image.isPrimary ? (
                <span className="bg-primary absolute top-2 left-2 rounded-md px-2 py-0.5 text-xs font-semibold text-white">
                  Principale
                </span>
              ) : null}
              {canWrite ? (
                <div className="absolute inset-x-0 bottom-0 flex justify-center gap-1 bg-gradient-to-t from-black/60 to-transparent p-2 pt-6">
                  {!image.isPrimary ? (
                    <PhotoAction
                      label={`Définir la photo ${index + 1} comme principale`}
                      disabled={busy}
                      onClick={() =>
                        setPrimary.mutate(image.id, {
                          onSuccess: () =>
                            toast.success('Photo principale modifiée.'),
                          onError: (error) => toast.error(errorMessage(error)),
                        })
                      }
                    >
                      <Star />
                    </PhotoAction>
                  ) : null}
                  {index > 0 ? (
                    <PhotoAction
                      label={`Déplacer la photo ${index + 1} vers la gauche`}
                      disabled={busy}
                      onClick={() => move(index, -1)}
                    >
                      <ChevronLeft />
                    </PhotoAction>
                  ) : null}
                  {index < images.length - 1 ? (
                    <PhotoAction
                      label={`Déplacer la photo ${index + 1} vers la droite`}
                      disabled={busy}
                      onClick={() => move(index, 1)}
                    >
                      <ChevronRight />
                    </PhotoAction>
                  ) : null}
                  <PhotoAction
                    label={`Supprimer la photo ${index + 1}`}
                    disabled={busy}
                    onClick={() => setToDelete(image)}
                  >
                    <Trash2 />
                  </PhotoAction>
                </div>
              ) : null}
            </li>
          ))}
          {canWrite && images.length < IMAGE_RULES.maxImages ? (
            <li>
              <button
                type="button"
                onClick={() => inputRef.current?.click()}
                disabled={busy}
                className="text-muted-foreground hover:border-primary hover:text-primary focus-visible:ring-ring/50 flex aspect-square w-full flex-col items-center justify-center gap-2 rounded-xl border-2 border-dashed p-3 text-center text-sm outline-none focus-visible:ring-3 disabled:opacity-50"
              >
                <ImagePlus className="size-7" aria-hidden />
                <span className="font-medium">Ajouter des photos</span>
                <span className="hidden text-xs sm:block">
                  ou glissez-les ici
                </span>
              </button>
            </li>
          ) : null}
        </ul>
      )}

      <ConfirmDialog
        open={toDelete !== null}
        onOpenChange={(open) => !open && setToDelete(null)}
        title="Supprimer la photo ?"
        description={
          toDelete?.isPrimary
            ? 'C’est la photo principale : la photo suivante la remplacera.'
            : 'La photo sera supprimée définitivement.'
        }
        confirmLabel="Supprimer"
        destructive
        pending={remove.isPending}
        onConfirm={confirmDelete}
      />
    </div>
  )
}

function PhotoAction({
  label,
  disabled,
  onClick,
  children,
}: {
  label: string
  disabled: boolean
  onClick: () => void
  children: ReactNode
}) {
  return (
    <Button
      type="button"
      size="icon-sm"
      variant="secondary"
      className="bg-white/90 hover:bg-white"
      aria-label={label}
      title={label}
      disabled={disabled}
      onClick={onClick}
    >
      {children}
    </Button>
  )
}

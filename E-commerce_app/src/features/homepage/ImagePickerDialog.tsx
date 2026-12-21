import { useRef, useState } from 'react'
import { Check, ImagePlus, Loader2 } from 'lucide-react'
import { toast } from 'sonner'
import { Button } from '@/components/ui/button'
import {
  Dialog,
  DialogContent,
  DialogDescription,
  DialogFooter,
  DialogHeader,
  DialogTitle,
} from '@/components/ui/dialog'
import { FormAlert } from '@/components/shared/FormAlert'
import { imageFileProblem } from '@/features/catalogue/products/images-api'
import { useProducts } from '@/features/catalogue/products/products-api'
import { ApiError } from '@/lib/api-client'
import { mediaUrl } from '@/lib/media'
import { cn } from '@/lib/utils'
import { useHomepageMutations, type HomepageImage } from './homepage-api'

/** A photo the merchant can pick: a banner image already sent, or the photo of one of their products. */
type Candidate =
  | { key: string; kind: 'image'; image: HomepageImage; label: string }
  | {
      key: string
      kind: 'product'
      productId: number
      url: string
      label: string
    }

/**
 * Chooses the images of a slide (D55): one image, or 2 or 3 for a collage, in the order they are clicked. The merchant
 * picks among the slide's current images, the photos of their products, and images sent from their computer. A
 * product photo is copied into the banner images only when the choice is confirmed.
 */
export function ImagePickerDialog({
  open,
  onOpenChange,
  count,
  current,
  onConfirm,
}: {
  open: boolean
  onOpenChange: (open: boolean) => void
  /** How many images the layout needs (1, 2 or 3). */
  count: number
  current: HomepageImage[]
  onConfirm: (images: HomepageImage[]) => void
}) {
  return (
    <Dialog open={open} onOpenChange={onOpenChange}>
      <DialogContent className="sm:max-w-2xl">
        {/* Mounted only while open: each opening starts from the slide's current images. */}
        {open ? (
          <PickerBody
            count={count}
            current={current}
            onCancel={() => onOpenChange(false)}
            onConfirm={(images) => {
              onConfirm(images)
              onOpenChange(false)
            }}
          />
        ) : null}
      </DialogContent>
    </Dialog>
  )
}

function PickerBody({
  count,
  current,
  onCancel,
  onConfirm,
}: {
  count: number
  current: HomepageImage[]
  onCancel: () => void
  onConfirm: (images: HomepageImage[]) => void
}) {
  const { uploadImage, copyProductPhoto } = useHomepageMutations()
  const products = useProducts({ sort: 'Newest', pageSize: 100 })
  const fileInput = useRef<HTMLInputElement>(null)
  const [sent, setSent] = useState<HomepageImage[]>([])
  const [selected, setSelected] = useState<string[]>(() =>
    current.slice(0, count).map((image) => `image-${image.id}`)
  )
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState<string>()

  const ownImages = [...current, ...sent].filter(
    (image, index, all) => all.findIndex((i) => i.id === image.id) === index
  )
  const candidates: Candidate[] = [
    ...ownImages.map((image, index) => ({
      key: `image-${image.id}`,
      kind: 'image' as const,
      image,
      label: `Image ${index + 1}`,
    })),
    ...(products.data?.items ?? [])
      .filter((p) => p.thumbnailUrl !== null)
      .map((p) => ({
        key: `product-${p.id}`,
        kind: 'product' as const,
        productId: p.id,
        url: p.thumbnailUrl as string,
        label: p.name,
      })),
  ]

  function toggle(key: string) {
    setError(undefined)
    setSelected((list) => {
      if (list.includes(key)) return list.filter((k) => k !== key)
      if (count === 1) return [key]
      return list.length >= count ? list : [...list, key]
    })
  }

  async function send(file: File) {
    const problem = imageFileProblem(file)
    if (problem) {
      setError(problem)
      return
    }
    setBusy(true)
    setError(undefined)
    try {
      const image = await uploadImage.mutateAsync(file)
      setSent((list) => [...list, image])
      const key = `image-${image.id}`
      setSelected((list) =>
        count === 1 ? [key] : list.length < count ? [...list, key] : list
      )
    } catch (caught) {
      setError(
        caught instanceof ApiError
          ? (caught.fieldErrors.file?.[0] ?? caught.message)
          : "L'image n'a pas pu être envoyée."
      )
    } finally {
      setBusy(false)
    }
  }

  async function confirm() {
    setBusy(true)
    setError(undefined)
    try {
      const images: HomepageImage[] = []
      for (const key of selected) {
        const candidate = candidates.find((c) => c.key === key)
        if (!candidate) continue
        images.push(
          candidate.kind === 'image'
            ? candidate.image
            : await copyProductPhoto.mutateAsync(candidate.productId)
        )
      }
      onConfirm(images)
    } catch (caught) {
      setError(
        caught instanceof Error
          ? caught.message
          : 'Les images n’ont pas pu être préparées.'
      )
      toast.error('Les images n’ont pas pu être préparées.')
    } finally {
      setBusy(false)
    }
  }

  return (
    <>
      <DialogHeader>
        <DialogTitle>Choisir les images de la diapositive</DialogTitle>
        <DialogDescription>
          {count === 1
            ? 'Sélectionnez une photo pour votre bannière.'
            : `Sélectionnez ${count} photos pour votre collage, dans l’ordre d’affichage.`}
        </DialogDescription>
      </DialogHeader>

      <div className="flex justify-end">
        <input
          ref={fileInput}
          type="file"
          accept="image/jpeg,image/png"
          className="sr-only"
          tabIndex={-1}
          aria-hidden
          onChange={(event) => {
            const file = event.target.files?.[0]
            event.target.value = ''
            if (file) void send(file)
          }}
        />
        <Button
          type="button"
          variant="outline"
          size="sm"
          disabled={busy}
          onClick={() => fileInput.current?.click()}
        >
          <ImagePlus className="size-3.5" aria-hidden />
          Envoyer une image
        </Button>
      </div>

      {error ? <FormAlert>{error}</FormAlert> : null}

      <div className="-mx-1 max-h-[24rem] overflow-y-auto px-1 py-1">
        {products.isPending && candidates.length === 0 ? (
          <p
            role="status"
            className="text-muted-foreground flex items-center gap-2 py-6 text-sm"
          >
            <Loader2 className="size-4 animate-spin" aria-hidden />
            Chargement des photos…
          </p>
        ) : candidates.length === 0 ? (
          <p className="text-muted-foreground py-6 text-center text-sm">
            Aucune photo : envoyez une image ou ajoutez des photos à vos
            produits.
          </p>
        ) : (
          <ul
            aria-label="Photos disponibles"
            className="grid grid-cols-3 gap-3 sm:grid-cols-4"
          >
            {candidates.map((candidate) => {
              const order = selected.indexOf(candidate.key)
              const checked = order !== -1
              const url =
                candidate.kind === 'image'
                  ? candidate.image.thumbnailUrl
                  : candidate.url
              return (
                <li key={candidate.key}>
                  <button
                    type="button"
                    aria-pressed={checked}
                    aria-label={
                      checked && count > 1
                        ? `${candidate.label} (${order + 1})`
                        : candidate.label
                    }
                    title={candidate.label}
                    onClick={() => toggle(candidate.key)}
                    className={cn(
                      'focus-visible:ring-ring/50 relative block aspect-square w-full overflow-hidden rounded-xl border-2 outline-none focus-visible:ring-3',
                      checked
                        ? 'border-primary ring-primary/30 ring-2'
                        : 'border-transparent hover:border-slate-300'
                    )}
                  >
                    <img
                      src={mediaUrl(url)}
                      alt=""
                      className="size-full object-cover"
                    />
                    {checked ? (
                      <span
                        aria-hidden
                        className="bg-primary absolute top-1.5 right-1.5 flex size-5 items-center justify-center rounded-md text-[11px] font-bold text-white shadow"
                      >
                        {count > 1 ? order + 1 : <Check className="size-3.5" />}
                      </span>
                    ) : null}
                  </button>
                </li>
              )
            })}
          </ul>
        )}
      </div>

      <DialogFooter className="items-center sm:justify-between">
        <p className="text-muted-foreground text-sm">
          {selected.length} image{selected.length > 1 ? 's' : ''} sélectionnée
          {selected.length > 1 ? 's' : ''} sur {count}
        </p>
        <div className="flex gap-2">
          <Button type="button" variant="outline" onClick={onCancel}>
            Annuler
          </Button>
          <Button
            type="button"
            disabled={busy || selected.length !== count}
            onClick={confirm}
          >
            {busy ? (
              <Loader2 className="size-4 animate-spin" aria-hidden />
            ) : null}
            Valider
          </Button>
        </div>
      </DialogFooter>
    </>
  )
}

import { useState } from 'react'
import { useQuery } from '@tanstack/react-query'
import { ArrowDown, ArrowUp, ImageUp, Trash2 } from 'lucide-react'
import { Button } from '@/components/ui/button'
import { SelectField } from '@/components/shared/SelectField'
import { TextAreaField } from '@/components/shared/TextAreaField'
import { TextField } from '@/components/shared/TextField'
import { useCategories } from '@/features/catalogue/categories/categories-api'
import {
  productKeys,
  productsApi,
} from '@/features/catalogue/products/products-api'
import { mediaUrl } from '@/lib/media'
import { cn } from '@/lib/utils'
import type { DraftSlide, SlideLayout } from './homepage-draft'
import { slideProblems } from './homepage-draft'
import {
  HOMEPAGE_RULES,
  imageFocusLabels,
  imageFocusPositions,
  imageFocuses,
  linkTypeLabels,
  textPositionLabels,
  textPositions,
  type HomepageLinkType,
  type HomepageTextPosition,
} from './homepage-shared'
import { ImagePickerDialog } from './ImagePickerDialog'
import { ProductPickerDialog } from './ProductPickerDialog'

/** Server messages of one slide, by field (image, title, text, buttonLabel, link). */
export type SlideErrors = Partial<
  Record<
    'image' | 'title' | 'text' | 'buttonLabel' | 'link' | 'textPosition',
    string
  >
>

/** "12 / 80 caractères": the field also refuses more than the limit (maxLength). */
function charCount(value: string, max: number) {
  return `${value.length} / ${max} caractères`
}

/** One slide of the banner: its image, texts and button (D55). */
export function SlideCard({
  slide,
  index,
  count,
  errors,
  onChange,
  onMove,
  onRemove,
}: {
  slide: DraftSlide
  index: number
  count: number
  errors: SlideErrors
  onChange: (slide: DraftSlide) => void
  onMove: (delta: -1 | 1) => void
  onRemove: () => void
}) {
  const [picking, setPicking] = useState(false)
  const [choosingImages, setChoosingImages] = useState(false)
  const categories = useCategories()
  const linkedProduct = useQuery({
    queryKey: productKeys.detail(slide.linkProductId ?? 0),
    queryFn: () => productsApi.get(slide.linkProductId ?? 0),
    enabled: slide.linkProductId !== null,
  })
  const hasButton = slide.buttonLabel.trim().length > 0
  const number = index + 1
  const linkError = errors.link ?? slideProblems(slide).link
  const imagesError = errors.image ?? slideProblems(slide).images

  return (
    <li className="rounded-xl border bg-white p-4">
      <div className="flex flex-wrap items-start gap-4">
        <div className="w-full space-y-2 sm:w-72">
          <Segmented
            legend="Type de mise en page"
            name={`layout-${number}`}
            value={slide.layout}
            options={layouts}
            onChange={(layout) =>
              onChange({
                ...slide,
                layout,
                images: slide.images.slice(0, layout),
              })
            }
          />
          {/* The images side by side, like the banner shows them. Empty places wait for an image. */}
          <div
            className="grid aspect-[12/4.5] w-full grid-rows-1 gap-0.5 overflow-hidden rounded-lg border bg-white"
            style={{
              gridTemplateColumns: `repeat(${slide.layout}, minmax(0, 1fr))`,
            }}
          >
            {Array.from({ length: slide.layout }, (_, place) => {
              const image = slide.images[place]
              return image ? (
                <img
                  key={place}
                  src={mediaUrl(image.thumbnailUrl)}
                  alt={`Image ${place + 1} de la diapositive ${number}`}
                  className="size-full object-cover"
                  style={{
                    objectPosition: imageFocusPositions[slide.imageFocus],
                  }}
                />
              ) : (
                <span
                  key={place}
                  aria-hidden
                  className="flex size-full items-center justify-center bg-slate-100 text-slate-400"
                >
                  <ImageUp className="size-4" />
                </span>
              )
            })}
          </div>
          <Segmented
            legend="Partie de l’image à garder"
            name={`focus-${number}`}
            value={slide.imageFocus}
            options={imageFocuses.map((focus) => ({
              value: focus,
              label: imageFocusLabels[focus],
            }))}
            onChange={(imageFocus) => onChange({ ...slide, imageFocus })}
          />
          <Button
            type="button"
            variant="outline"
            size="sm"
            className="w-full"
            onClick={() => setChoosingImages(true)}
            aria-label={`Choisir les images de la diapositive ${number} (${slide.layout})`}
          >
            <ImageUp className="size-3.5" aria-hidden />
            Choisir les images ({slide.layout})
          </Button>
          {imagesError ? (
            <p role="alert" className="text-destructive text-xs">
              {imagesError}
            </p>
          ) : null}
          <ImagePickerDialog
            open={choosingImages}
            onOpenChange={setChoosingImages}
            count={slide.layout}
            current={slide.images}
            onConfirm={(images) => onChange({ ...slide, images })}
          />
        </div>

        <div className="min-w-0 flex-1 space-y-3">
          <div className="flex items-center justify-between gap-2">
            <p className="font-semibold">Diapositive {number}</p>
            <div className="flex items-center gap-1">
              <Button
                type="button"
                variant="ghost"
                size="icon-sm"
                disabled={index === 0}
                onClick={() => onMove(-1)}
                aria-label={`Monter la diapositive ${number}`}
              >
                <ArrowUp aria-hidden />
              </Button>
              <Button
                type="button"
                variant="ghost"
                size="icon-sm"
                disabled={index === count - 1}
                onClick={() => onMove(1)}
                aria-label={`Descendre la diapositive ${number}`}
              >
                <ArrowDown aria-hidden />
              </Button>
              <Button
                type="button"
                variant="ghost"
                size="icon-sm"
                className="text-destructive hover:text-destructive"
                onClick={onRemove}
                aria-label={`Supprimer la diapositive ${number}`}
              >
                <Trash2 aria-hidden />
              </Button>
            </div>
          </div>

          <TextField
            label="Titre (facultatif)"
            value={slide.title}
            maxLength={HOMEPAGE_RULES.titleMaxLength}
            onChange={(event) =>
              onChange({ ...slide, title: event.target.value })
            }
            error={errors.title}
            hint={charCount(slide.title, HOMEPAGE_RULES.titleMaxLength)}
            placeholder="Ex. : Nouvelle collection"
          />
          <TextAreaField
            label="Texte (facultatif)"
            rows={2}
            value={slide.text}
            maxLength={HOMEPAGE_RULES.textMaxLength}
            onChange={(event) =>
              onChange({ ...slide, text: event.target.value })
            }
            error={errors.text}
            hint={charCount(slide.text, HOMEPAGE_RULES.textMaxLength)}
          />
          <TextPositionPicker
            slideNumber={number}
            value={slide.textPosition}
            error={errors.textPosition}
            onChange={(textPosition) => onChange({ ...slide, textPosition })}
          />
          <div className="grid gap-3 sm:grid-cols-2">
            <TextField
              label="Texte du bouton (facultatif)"
              value={slide.buttonLabel}
              maxLength={HOMEPAGE_RULES.buttonMaxLength}
              onChange={(event) =>
                onChange({ ...slide, buttonLabel: event.target.value })
              }
              error={errors.buttonLabel}
              hint={
                hasButton
                  ? charCount(slide.buttonLabel, HOMEPAGE_RULES.buttonMaxLength)
                  : 'Sans texte : pas de bouton.'
              }
              placeholder="Ex. : Découvrir"
            />
            <SelectField
              label="Le bouton mène à"
              value={slide.linkType}
              disabled={!hasButton}
              onChange={(event) =>
                onChange({
                  ...slide,
                  linkType: event.target.value as HomepageLinkType,
                  linkCategoryId: null,
                  linkProductId: null,
                })
              }
            >
              {(Object.keys(linkTypeLabels) as HomepageLinkType[]).map(
                (type) => (
                  <option key={type} value={type}>
                    {linkTypeLabels[type]}
                  </option>
                )
              )}
            </SelectField>
          </div>

          {hasButton && slide.linkType === 'Category' ? (
            <SelectField
              label="Catégorie"
              value={slide.linkCategoryId ?? ''}
              error={linkError}
              onChange={(event) =>
                onChange({
                  ...slide,
                  linkCategoryId: event.target.value
                    ? Number(event.target.value)
                    : null,
                })
              }
            >
              <option value="">Choisir une catégorie…</option>
              {(categories.data ?? []).map((category) => (
                <option key={category.id} value={category.id}>
                  {category.name}
                </option>
              ))}
            </SelectField>
          ) : null}

          {hasButton && slide.linkType === 'Product' ? (
            <div className="space-y-1">
              <p className="text-sm font-medium">Produit</p>
              <div className="flex flex-wrap items-center gap-2">
                <span className="text-sm">
                  {slide.linkProductId === null
                    ? 'Aucun produit choisi'
                    : (linkedProduct.data?.name ?? 'Produit choisi')}
                </span>
                <Button
                  type="button"
                  variant="outline"
                  size="sm"
                  onClick={() => setPicking(true)}
                >
                  {slide.linkProductId === null ? 'Choisir' : 'Changer'}
                </Button>
              </div>
              {linkError ? (
                <p role="alert" className="text-destructive text-sm">
                  {linkError}
                </p>
              ) : null}
              <ProductPickerDialog
                open={picking}
                onOpenChange={setPicking}
                title="Produit du bouton"
                description={`Le bouton de la diapositive ${number} ouvrira la page de ce produit.`}
                pickedIds={
                  slide.linkProductId === null ? [] : [slide.linkProductId]
                }
                onPick={(product) =>
                  onChange({ ...slide, linkProductId: product.id })
                }
              />
            </div>
          ) : hasButton && slide.linkType !== 'Category' && linkError ? (
            <p role="alert" className="text-destructive text-sm">
              {linkError}
            </p>
          ) : null}
        </div>
      </div>
    </li>
  )
}

/**
 * Where the title, text and button sit on the image: five choices from far left to far right, each drawn as a
 * small banner with its text block (radio buttons: one choice, arrow keys move between them).
 */
function TextPositionPicker({
  slideNumber,
  value,
  error,
  onChange,
}: {
  slideNumber: number
  value: HomepageTextPosition
  error?: string
  onChange: (value: HomepageTextPosition) => void
}) {
  const name = `text-position-${slideNumber}`
  return (
    <fieldset className="space-y-2">
      <legend className="text-sm font-medium">Position du texte</legend>
      <div className="grid grid-cols-5 gap-2">
        {textPositions.map((position, index) => {
          const checked = value === position
          return (
            <label
              key={position}
              className={cn(
                'has-[:focus-visible]:ring-ring/50 flex cursor-pointer flex-col items-center gap-1.5 rounded-lg border p-1.5 text-center text-[11px] leading-tight transition-colors has-[:focus-visible]:ring-3',
                checked
                  ? 'border-primary bg-primary/5 text-foreground font-medium'
                  : 'text-muted-foreground hover:bg-muted'
              )}
            >
              <input
                type="radio"
                name={name}
                value={position}
                checked={checked}
                onChange={() => onChange(position)}
                className="sr-only"
              />
              <span
                aria-hidden
                className="flex h-7 w-full items-center rounded bg-slate-200 px-1"
                style={{
                  justifyContent:
                    index < 2
                      ? 'flex-start'
                      : index === 2
                        ? 'center'
                        : 'flex-end',
                  paddingLeft: index === 1 ? '22%' : undefined,
                  paddingRight: index === 3 ? '22%' : undefined,
                }}
              >
                <span
                  className={cn(
                    'block h-3.5 w-5 rounded-sm',
                    checked ? 'bg-primary' : 'bg-slate-400'
                  )}
                />
              </span>
              {textPositionLabels[position]}
            </label>
          )
        })}
      </div>
      {error ? (
        <p role="alert" className="text-destructive text-sm">
          {error}
        </p>
      ) : null}
    </fieldset>
  )
}

const layouts: { value: SlideLayout; label: string }[] = [
  { value: 1, label: 'Une image' },
  { value: 2, label: 'Collage de 2' },
  { value: 3, label: 'Collage de 3' },
]

/**
 * A row of text choices (one at a time): "Type de mise en page" and "Partie de l’image à garder". Radio buttons, so
 * the arrow keys move between the choices.
 */
function Segmented<T extends string | number>({
  legend,
  name,
  value,
  options,
  onChange,
}: {
  legend: string
  name: string
  value: T
  options: { value: T; label: string }[]
  onChange: (value: T) => void
}) {
  return (
    <fieldset className="space-y-1.5">
      <legend className="text-sm font-medium">{legend}</legend>
      <div className="flex overflow-hidden rounded-lg border">
        {options.map((option) => {
          const checked = value === option.value
          return (
            <label
              key={String(option.value)}
              className={cn(
                'has-[:focus-visible]:ring-ring/50 flex flex-1 cursor-pointer items-center justify-center border-l px-2 py-1.5 text-center text-xs whitespace-nowrap transition-colors first:border-l-0 has-[:focus-visible]:ring-3 has-[:focus-visible]:ring-inset',
                checked
                  ? 'bg-primary/10 text-primary font-semibold'
                  : 'text-muted-foreground hover:bg-muted'
              )}
            >
              <input
                type="radio"
                name={name}
                value={String(option.value)}
                checked={checked}
                onChange={() => onChange(option.value)}
                className="sr-only"
              />
              {option.label}
            </label>
          )
        })}
      </div>
    </fieldset>
  )
}

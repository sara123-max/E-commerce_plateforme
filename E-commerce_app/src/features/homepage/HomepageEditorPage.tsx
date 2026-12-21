import { useRef, useState, type ReactNode } from 'react'
import {
  ArrowDown,
  ArrowUp,
  ExternalLink,
  ImagePlus,
  Loader2,
  PackagePlus,
  Trash2,
} from 'lucide-react'
import { toast } from 'sonner'
import { Button } from '@/components/ui/button'
import { FormAlert } from '@/components/shared/FormAlert'
import { PageHeader } from '@/components/shared/PageHeader'
import { StatusPill } from '@/components/shared/StatusPill'
import { useSession } from '@/features/auth/session/use-session'
import { imageFileProblem } from '@/features/catalogue/products/images-api'
import { formatDate } from '@/features/orders/order-labels'
import { ApiError } from '@/lib/api-client'
import { formatPrice } from '@/lib/money'
import { storefrontUrl } from '@/lib/shop-host'
import { cn } from '@/lib/utils'
import {
  useHomepageEditor,
  useHomepageMutations,
  type HomepageEditor,
} from './homepage-api'
import {
  draftFrom,
  moveItem,
  newSlide,
  slideProblems,
  toSaveInput,
  type DraftSlide,
  type HomepageDraft,
} from './homepage-draft'
import {
  HOMEPAGE_RULES,
  sectionDescriptions,
  sectionLabels,
} from './homepage-shared'
import { HomepagePreview } from './HomepagePreview'
import { ProductPickerDialog, Thumbnail } from './ProductPickerDialog'
import { SlideCard, type SlideErrors } from './SlideCard'

/**
 * Home page editor (US-072, D55): the merchant shows, hides and orders the sections, builds the banner from their
 * images and picks their featured products, with a preview beside. Nothing reaches visitors until "Publier".
 */
export function HomepageEditorPage() {
  const page = useHomepageEditor()

  return (
    <section>
      {page.isPending ? (
        <>
          <PageHeader title="Page d'accueil" />
          <p
            role="status"
            className="text-muted-foreground flex items-center gap-2 py-10 text-sm"
          >
            <Loader2 className="size-4 animate-spin" aria-hidden />
            Chargement de la page d'accueil…
          </p>
        </>
      ) : page.isError ? (
        <>
          <PageHeader title="Page d'accueil" />
          <FormAlert>{page.error.message}</FormAlert>
        </>
      ) : (
        // A new publication gives a new key: the form starts again from what is online.
        <HomepageForm
          key={page.data.publishedAt ?? 'automatic'}
          page={page.data}
        />
      )}
    </section>
  )
}

type Errors = Record<string, string[]>

function HomepageForm({ page }: { page: HomepageEditor }) {
  const session = useSession()
  const store =
    session.status === 'authenticated' ? session.session.store : null
  const { save, uploadImage, setAutomatic } = useHomepageMutations()
  const [draft, setDraft] = useState<HomepageDraft>(() => draftFrom(page))
  const [errors, setErrors] = useState<Errors>({})
  const [formError, setFormError] = useState<string>()
  const [uploading, setUploading] = useState<string | null>(null)
  const [picking, setPicking] = useState(false)
  const addInput = useRef<HTMLInputElement>(null)

  const published = JSON.stringify(toSaveInput(draftFrom(page)))
  const changed = JSON.stringify(toSaveInput(draft)) !== published
  const canPublish = (changed || !page.isCustomized) && !save.isPending

  function update(next: (current: HomepageDraft) => HomepageDraft) {
    setDraft(next)
    setErrors({})
    setFormError(undefined)
  }

  async function upload(file: File, target: string) {
    const problem = imageFileProblem(file)
    if (problem) {
      toast.error(problem)
      return null
    }
    setUploading(target)
    try {
      return await uploadImage.mutateAsync(file)
    } catch (error) {
      toast.error(
        error instanceof ApiError
          ? (error.fieldErrors.file?.[0] ?? error.message)
          : "L'image n'a pas pu être envoyée."
      )
      return null
    } finally {
      setUploading(null)
    }
  }

  async function addSlide(file: File) {
    const image = await upload(file, 'new')
    if (!image) return
    update((d) => ({
      ...d,
      slides: [...d.slides, newSlide([image], `new-${image.id}-${Date.now()}`)],
    }))
  }

  async function publish() {
    setFormError(undefined)
    if (draft.slides.some((slide) => slideProblems(slide).images)) {
      setFormError(
        'Choisissez toutes les images des diapositives avant de publier.'
      )
      return
    }
    if (draft.slides.some((slide) => slideProblems(slide).link)) {
      setFormError('Complétez les liens des boutons avant de publier.')
      return
    }
    try {
      await save.mutateAsync(toSaveInput(draft))
      toast.success('Votre page d\u2019accueil est en ligne.')
    } catch (error) {
      if (
        error instanceof ApiError &&
        Object.keys(error.fieldErrors).length > 0
      ) {
        setErrors(error.fieldErrors)
        setFormError('Certaines informations sont à corriger.')
      } else {
        setFormError(
          error instanceof Error
            ? error.message
            : 'La page n\u2019a pas pu être publiée.'
        )
      }
    }
  }

  const slideErrors = (index: number): SlideErrors => {
    const of = (field: string) => errors[`slides[${index}].${field}`]?.[0]
    return {
      image: of('image'),
      title: of('title'),
      text: of('text'),
      buttonLabel: of('buttonLabel'),
      link: of('link'),
      textPosition: of('textPosition'),
    }
  }

  return (
    <>
      <PageHeader
        title="Page d'accueil"
        description="Choisissez ce que vos visiteurs voient en premier sur votre boutique."
        actions={
          <>
            {changed ? (
              <StatusPill tone="warning">Modifications non publiées</StatusPill>
            ) : (
              <span className="text-muted-foreground text-sm">
                {page.isCustomized && page.showsAutomaticPage
                  ? 'Page automatique en ligne'
                  : page.isCustomized && page.publishedAt
                    ? `Publiée le ${formatDate(page.publishedAt)}`
                    : 'Page automatique'}
              </span>
            )}
            {changed ? (
              <Button
                type="button"
                variant="outline"
                size="lg"
                disabled={save.isPending}
                onClick={() => update(() => draftFrom(page))}
              >
                Annuler les modifications
              </Button>
            ) : null}
            <Button
              type="button"
              size="lg"
              disabled={!canPublish}
              onClick={publish}
            >
              {save.isPending ? (
                <Loader2 className="size-4 animate-spin" aria-hidden />
              ) : null}
              Publier
            </Button>
          </>
        }
      />

      {formError ? (
        <div className="mb-4">
          <FormAlert>{formError}</FormAlert>
        </div>
      ) : null}

      <div className="grid items-start gap-6 xl:grid-cols-[minmax(0,1fr)_26rem]">
        <div className="min-w-0 space-y-6">
          {/* ── Sections ─────────────────────────────────────────────── */}
          <Card
            title="Sections"
            description="Affichez ou masquez chaque section et choisissez leur ordre."
            error={errors.sections?.[0]}
          >
            <ul aria-label="Sections de la page" className="divide-y">
              {draft.sections.map((section, index) => {
                const label = sectionLabels[section.type]
                return (
                  <li
                    key={section.type}
                    className="flex items-center gap-3 py-3"
                  >
                    <span className="bg-muted text-muted-foreground flex size-7 shrink-0 items-center justify-center rounded-md text-xs font-semibold">
                      {index + 1}
                    </span>
                    <div className="min-w-0 flex-1">
                      <p
                        className={cn(
                          'font-medium',
                          !section.isVisible && 'text-muted-foreground'
                        )}
                      >
                        {label}
                      </p>
                      <p className="text-muted-foreground text-xs">
                        {sectionDescriptions[section.type]}
                      </p>
                    </div>
                    <Button
                      type="button"
                      variant="ghost"
                      size="icon-sm"
                      disabled={index === 0}
                      onClick={() =>
                        update((d) => ({
                          ...d,
                          sections: moveItem(d.sections, index, -1),
                        }))
                      }
                      aria-label={`Monter la section ${label}`}
                    >
                      <ArrowUp aria-hidden />
                    </Button>
                    <Button
                      type="button"
                      variant="ghost"
                      size="icon-sm"
                      disabled={index === draft.sections.length - 1}
                      onClick={() =>
                        update((d) => ({
                          ...d,
                          sections: moveItem(d.sections, index, 1),
                        }))
                      }
                      aria-label={`Descendre la section ${label}`}
                    >
                      <ArrowDown aria-hidden />
                    </Button>
                    <VisibilitySwitch
                      label={label}
                      checked={section.isVisible}
                      onChange={(isVisible) =>
                        update((d) => ({
                          ...d,
                          sections: d.sections.map((s) =>
                            s.type === section.type ? { ...s, isVisible } : s
                          ),
                        }))
                      }
                    />
                  </li>
                )
              })}
            </ul>
          </Card>

          {/* ── Slider ───────────────────────────────────────────────── */}
          <Card
            title="Bannière"
            description={`Jusqu'à ${HOMEPAGE_RULES.maxSlides} images. JPG ou PNG, 5 Mo maximum ; format conseillé : paysage 1920 × 720 px (le haut ou le bas d’une photo plus haute est coupé : choisissez la partie à garder).`}
            error={errors.slides?.[0]}
            action={
              <>
                <input
                  ref={addInput}
                  type="file"
                  accept="image/jpeg,image/png"
                  className="sr-only"
                  tabIndex={-1}
                  aria-hidden
                  onChange={(event) => {
                    const file = event.target.files?.[0]
                    event.target.value = ''
                    if (file) void addSlide(file)
                  }}
                />
                <Button
                  type="button"
                  variant="outline"
                  disabled={
                    draft.slides.length >= HOMEPAGE_RULES.maxSlides ||
                    uploading !== null
                  }
                  onClick={() => addInput.current?.click()}
                >
                  {uploading === 'new' ? (
                    <Loader2 className="size-4 animate-spin" aria-hidden />
                  ) : (
                    <ImagePlus className="size-4" aria-hidden />
                  )}
                  Ajouter une diapositive
                </Button>
              </>
            }
          >
            {draft.slides.length === 0 ? (
              <p className="text-muted-foreground rounded-xl border border-dashed p-6 text-center text-sm">
                Aucune diapositive : vos visiteurs voient la bannière
                automatique (nom de la boutique et photos de vos produits).
              </p>
            ) : (
              <ol aria-label="Diapositives" className="space-y-3">
                {draft.slides.map((slide, index) => (
                  <SlideCard
                    key={slide.key}
                    slide={slide}
                    index={index}
                    count={draft.slides.length}
                    errors={slideErrors(index)}
                    onChange={(next: DraftSlide) =>
                      update((d) => ({
                        ...d,
                        slides: d.slides.map((s) =>
                          s.key === slide.key ? next : s
                        ),
                      }))
                    }
                    onMove={(delta) =>
                      update((d) => ({
                        ...d,
                        slides: moveItem(d.slides, index, delta),
                      }))
                    }
                    onRemove={() =>
                      update((d) => ({
                        ...d,
                        slides: d.slides.filter((s) => s.key !== slide.key),
                      }))
                    }
                  />
                ))}
              </ol>
            )}
          </Card>

          {/* ── Featured products ───────────────────────────────────── */}
          <Card
            title={`Produits vedettes (${draft.featured.length} / ${HOMEPAGE_RULES.maxFeaturedProducts})`}
            description="Les produits que vous voulez mettre en avant, dans votre ordre."
            error={errors.featuredProducts?.[0]}
            action={
              <Button
                type="button"
                variant="outline"
                disabled={
                  draft.featured.length >= HOMEPAGE_RULES.maxFeaturedProducts
                }
                onClick={() => setPicking(true)}
              >
                <PackagePlus className="size-4" aria-hidden />
                Ajouter des produits
              </Button>
            }
          >
            {draft.featured.length === 0 ? (
              <p className="text-muted-foreground rounded-xl border border-dashed p-6 text-center text-sm">
                Aucun produit choisi : la section n'apparaît pas sur la
                boutique.
              </p>
            ) : (
              <ol aria-label="Produits vedettes" className="divide-y">
                {draft.featured.map((product, index) => (
                  <li
                    key={product.productId}
                    className="flex items-center gap-3 py-2.5"
                  >
                    <Thumbnail url={product.imageUrl} />
                    <div className="min-w-0 flex-1">
                      <p className="truncate text-sm font-medium">
                        {product.name}
                      </p>
                      <p className="text-muted-foreground text-xs">
                        {formatPrice(product.promoPrice ?? product.price)}
                      </p>
                    </div>
                    {product.status === 'Inactive' ? (
                      <StatusPill tone="neutral">
                        Masqué (produit inactif)
                      </StatusPill>
                    ) : null}
                    <Button
                      type="button"
                      variant="ghost"
                      size="icon-sm"
                      disabled={index === 0}
                      onClick={() =>
                        update((d) => ({
                          ...d,
                          featured: moveItem(d.featured, index, -1),
                        }))
                      }
                      aria-label={`Monter ${product.name}`}
                    >
                      <ArrowUp aria-hidden />
                    </Button>
                    <Button
                      type="button"
                      variant="ghost"
                      size="icon-sm"
                      disabled={index === draft.featured.length - 1}
                      onClick={() =>
                        update((d) => ({
                          ...d,
                          featured: moveItem(d.featured, index, 1),
                        }))
                      }
                      aria-label={`Descendre ${product.name}`}
                    >
                      <ArrowDown aria-hidden />
                    </Button>
                    <Button
                      type="button"
                      variant="ghost"
                      size="icon-sm"
                      className="text-destructive hover:text-destructive"
                      onClick={() =>
                        update((d) => ({
                          ...d,
                          featured: d.featured.filter(
                            (p) => p.productId !== product.productId
                          ),
                        }))
                      }
                      aria-label={`Retirer ${product.name}`}
                    >
                      <Trash2 aria-hidden />
                    </Button>
                  </li>
                ))}
              </ol>
            )}
            <ProductPickerDialog
              open={picking}
              onOpenChange={setPicking}
              keepOpen
              title="Ajouter des produits vedettes"
              description={`${draft.featured.length} / ${HOMEPAGE_RULES.maxFeaturedProducts} produits choisis.`}
              pickedIds={draft.featured.map((p) => p.productId)}
              canPickMore={
                draft.featured.length < HOMEPAGE_RULES.maxFeaturedProducts
              }
              onPick={(product) =>
                update((d) =>
                  d.featured.some((p) => p.productId === product.id) ||
                  d.featured.length >= HOMEPAGE_RULES.maxFeaturedProducts
                    ? d
                    : {
                        ...d,
                        featured: [
                          ...d.featured,
                          {
                            productId: product.id,
                            name: product.name,
                            imageUrl: product.thumbnailUrl,
                            price: product.price,
                            promoPrice: product.promoPrice,
                            status: product.status,
                          },
                        ],
                      }
                )
              }
            />
          </Card>
        </div>

        {/* ── Preview ─────────────────────────────────────────────── */}
        <aside className="space-y-4 xl:sticky xl:top-24">
          <section
            aria-label="Aperçu"
            className="space-y-3 rounded-2xl border border-slate-200/80 bg-white p-4 shadow-sm"
          >
            <div className="flex items-center justify-between gap-2">
              <h2 className="font-bold">Aperçu</h2>
              {store ? (
                <a
                  href={storefrontUrl(store.subdomain)}
                  target="_blank"
                  rel="noopener noreferrer"
                  className="text-primary inline-flex items-center gap-1 text-sm font-medium hover:underline"
                >
                  Voir la boutique en ligne
                  <ExternalLink className="size-3.5" aria-hidden />
                  <span className="sr-only">(nouvel onglet)</span>
                </a>
              ) : null}
            </div>
            <HomepagePreview
              draft={draft}
              shopName={store?.name ?? 'Votre boutique'}
            />
            <p className="text-muted-foreground text-xs">
              Aperçu réduit de la page publiée. La boutique en ligne change
              après « Publier ».
            </p>
          </section>

          {page.isCustomized ? (
            <AutomaticPageCard
              on={page.showsAutomaticPage}
              pending={setAutomatic.isPending}
              onChange={async (enabled) => {
                try {
                  await setAutomatic.mutateAsync(enabled)
                  toast.success(
                    enabled
                      ? 'Votre boutique affiche la page automatique. Votre page est gardée.'
                      : 'Votre page d\u2019accueil est de nouveau en ligne.'
                  )
                } catch (error) {
                  toast.error(
                    error instanceof Error
                      ? error.message
                      : 'Action impossible.'
                  )
                }
              }}
            />
          ) : null}
        </aside>
      </div>
    </>
  )
}

function Card({
  title,
  description,
  action,
  error,
  children,
}: {
  title: string
  description: string
  action?: ReactNode
  error?: string
  children: ReactNode
}) {
  return (
    <section
      aria-label={title}
      className="rounded-2xl border border-slate-200/80 bg-white p-5 shadow-sm"
    >
      <div className="mb-4 flex flex-wrap items-start justify-between gap-3">
        <div className="min-w-0 space-y-1">
          <h2 className="text-base font-bold">{title}</h2>
          <p className="text-muted-foreground text-sm">{description}</p>
        </div>
        {action ? (
          <div className="flex items-center gap-2">{action}</div>
        ) : null}
      </div>
      {error ? (
        <p role="alert" className="text-destructive mb-3 text-sm">
          {error}
        </p>
      ) : null}
      {children}
    </section>
  )
}

function VisibilitySwitch({
  label,
  checked,
  onChange,
}: {
  label: string
  checked: boolean
  onChange: (checked: boolean) => void
}) {
  return (
    <button
      type="button"
      role="switch"
      aria-checked={checked}
      aria-label={`Afficher la section ${label}`}
      onClick={() => onChange(!checked)}
      className={cn(
        'focus-visible:ring-ring/50 relative inline-flex h-6 w-11 shrink-0 items-center rounded-full transition-colors outline-none focus-visible:ring-3',
        checked ? 'bg-[var(--tone-accent,#2563eb)]' : 'bg-slate-300'
      )}
    >
      <span
        aria-hidden
        className={cn(
          'inline-block size-5 rounded-full bg-white shadow transition-transform',
          checked ? 'translate-x-5' : 'translate-x-0.5'
        )}
      />
    </button>
  )
}

/**
 * Switch between the merchant's own page and the automatic page (D55). Their own page stays saved: switching back puts
 * it online exactly as it was. Soft grey on purpose: it is a fallback, not the main action of the page.
 */
function AutomaticPageCard({
  on,
  pending,
  onChange,
}: {
  on: boolean
  pending: boolean
  onChange: (enabled: boolean) => void
}) {
  return (
    <section
      aria-label="Page automatique"
      className="space-y-1.5 rounded-2xl border border-slate-200/80 bg-white p-4 shadow-sm"
    >
      <div className="flex items-center justify-between gap-3">
        <h2 className="font-bold">Revenir à la page automatique</h2>
        <GreySwitch
          label="Afficher la page automatique"
          checked={on}
          disabled={pending}
          onChange={onChange}
        />
      </div>
      <p className="text-muted-foreground text-xs leading-relaxed">
        {on
          ? 'Vos visiteurs voient la page automatique (bannière, nouveautés et promotions). Votre page personnalisée est gardée : désactivez pour la remettre en ligne, ou publiez-la.'
          : 'Affiche la page automatique sans perdre votre page : vous pourrez la remettre en ligne à tout moment.'}
      </p>
    </section>
  )
}

/** A large round knob on a thin see-through track (Material-like switch): soft grey when off, standard blue when on. */
function GreySwitch({
  label,
  checked,
  disabled,
  onChange,
}: {
  label: string
  checked: boolean
  disabled?: boolean
  onChange: (checked: boolean) => void
}) {
  return (
    <button
      type="button"
      role="switch"
      aria-checked={checked}
      aria-label={label}
      disabled={disabled}
      onClick={() => onChange(!checked)}
      className="group relative inline-flex h-7 w-12 shrink-0 items-center rounded-full outline-none focus-visible:ring-3 focus-visible:ring-[#2563EB]/40 disabled:cursor-wait disabled:opacity-60"
    >
      <span
        aria-hidden
        className={cn(
          'absolute inset-x-1 h-3.5 rounded-full transition-colors',
          checked ? 'bg-[#2563EB]/35' : 'bg-[#C9CED6]/55'
        )}
      />
      <span
        aria-hidden
        className={cn(
          'relative size-6 rounded-full shadow-md transition-all duration-200',
          checked
            ? 'translate-x-6 bg-[#2563EB]'
            : 'translate-x-0 bg-[#C9CED6] group-hover:bg-[#B8BEC8]'
        )}
      />
    </button>
  )
}

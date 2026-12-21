import type {
  HomepageEditor,
  HomepageFeaturedProduct,
  HomepageImage,
  HomepageSection,
  SaveHomepageInput,
} from './homepage-api'
import type {
  HomepageImageFocus,
  HomepageLinkType,
  HomepageTextPosition,
} from './homepage-shared'

/** A slide while it is being edited (texts as typed; the link kind always has a value). */
export interface DraftSlide {
  /** Stable key for React lists (a new slide gets one when it is added). */
  key: string
  /** One image, or 2 or 3 side by side (collage). */
  layout: SlideLayout
  /** The chosen images, in collage order (may be fewer than the layout asks while editing). */
  images: HomepageImage[]
  title: string
  text: string
  buttonLabel: string
  linkType: HomepageLinkType
  linkCategoryId: number | null
  linkProductId: number | null
  textPosition: HomepageTextPosition
  /** Part of the images kept when the banner crops them. */
  imageFocus: HomepageImageFocus
}

export type SlideLayout = 1 | 2 | 3

/** The page being edited: nothing reaches visitors until it is published. */
export interface HomepageDraft {
  sections: HomepageSection[]
  slides: DraftSlide[]
  featured: HomepageFeaturedProduct[]
}

export function draftFrom(page: HomepageEditor): HomepageDraft {
  return {
    sections: page.sections.map((s) => ({ ...s })),
    slides: page.slides.map((slide, index) => ({
      key: `saved-${index}`,
      ...withImages(slide.images?.length ? slide.images : [slide.image]),
      title: slide.title ?? '',
      text: slide.text ?? '',
      buttonLabel: slide.buttonLabel ?? '',
      linkType: slide.link?.type ?? 'Catalogue',
      linkCategoryId: slide.link?.categoryId ?? null,
      linkProductId: slide.link?.productId ?? null,
      textPosition: slide.textPosition,
      imageFocus: slide.imageFocus ?? 'Center',
    })),
    featured: [...page.featuredProducts],
  }
}

function withImages(images: HomepageImage[]) {
  return {
    images,
    layout: Math.min(Math.max(images.length, 1), 3) as SlideLayout,
  }
}

export function newSlide(images: HomepageImage[], key: string): DraftSlide {
  return {
    key,
    ...withImages(images),
    title: '',
    text: '',
    buttonLabel: '',
    linkType: 'Catalogue',
    linkCategoryId: null,
    linkProductId: null,
    textPosition: 'Left',
    imageFocus: 'Center',
  }
}

/**
 * What is published: trimmed texts, empty texts as null, and a link only when the slide has a button (with only the
 * id its kind needs).
 */
export function toSaveInput(draft: HomepageDraft): SaveHomepageInput {
  return {
    sections: draft.sections.map(({ type, isVisible }) => ({
      type,
      isVisible,
    })),
    slides: draft.slides.map((slide) => {
      const buttonLabel = slide.buttonLabel.trim() || null
      return {
        imageId: slide.images[0]?.id ?? 0,
        imageIds: slide.images.map((image) => image.id),
        title: slide.title.trim() || null,
        text: slide.text.trim() || null,
        buttonLabel,
        linkType: buttonLabel ? slide.linkType : null,
        linkCategoryId:
          buttonLabel && slide.linkType === 'Category'
            ? slide.linkCategoryId
            : null,
        linkProductId:
          buttonLabel && slide.linkType === 'Product'
            ? slide.linkProductId
            : null,
        textPosition: slide.textPosition,
        imageFocus: slide.imageFocus,
      }
    }),
    featuredProductIds: draft.featured.map((p) => p.productId),
  }
}

/** The list with the item at `index` moved by `delta` places (unchanged when it would leave the list). */
export function moveItem<T>(list: T[], index: number, delta: -1 | 1): T[] {
  const target = index + delta
  if (target < 0 || target >= list.length) return list
  const next = [...list]
  const [item] = next.splice(index, 1)
  next.splice(target, 0, item)
  return next
}

/** French problem with a slide before publishing (the server checks again), per field. */
export function slideProblems(slide: DraftSlide): {
  images?: string
  link?: string
} {
  if (slide.images.length !== slide.layout) {
    return {
      images:
        slide.layout === 1
          ? 'Choisissez une image.'
          : `Choisissez ${slide.layout} images pour le collage.`,
    }
  }
  if (!slide.buttonLabel.trim()) return {}
  if (slide.linkType === 'Category' && slide.linkCategoryId === null) {
    return { link: 'Choisissez la catégorie vers laquelle mène le bouton.' }
  }
  if (slide.linkType === 'Product' && slide.linkProductId === null) {
    return { link: 'Choisissez le produit vers lequel mène le bouton.' }
  }
  return {}
}

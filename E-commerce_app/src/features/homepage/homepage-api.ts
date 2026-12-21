import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { apiClient } from '@/lib/api-client'
import type { ProductStatus } from '@/features/catalogue/products/products-api'
import type {
  HomepageLink,
  HomepageLinkType,
  HomepageImageFocus,
  HomepageSectionType,
  HomepageTextPosition,
} from './homepage-shared'

/** Mirrors HomepageEditorDto (D55). */
export interface HomepageEditor {
  /** True once the shop has published its own page. */
  isCustomized: boolean
  /** Visitors see the automatic page: never published, or switched back to it (the own page is kept). */
  showsAutomaticPage: boolean
  publishedAt: string | null
  /** Every editable section, in page order. */
  sections: HomepageSection[]
  slides: HomepageSlide[]
  featuredProducts: HomepageFeaturedProduct[]
}

export interface HomepageSection {
  type: HomepageSectionType
  isVisible: boolean
}

export interface HomepageImage {
  id: number
  /** Up to 1920 px. */
  url: string
  /** Up to 480 px. */
  thumbnailUrl: string
  width: number
  height: number
}

export interface HomepageSlide {
  /** The first (or only) image. */
  image: HomepageImage
  /** Every image in collage order (1 to 3, the first included). */
  images: HomepageImage[]
  title: string | null
  text: string | null
  buttonLabel: string | null
  link: HomepageLink | null
  textPosition: HomepageTextPosition
  imageFocus: HomepageImageFocus
}

export interface HomepageFeaturedProduct {
  productId: number
  name: string
  imageUrl: string | null
  price: number
  promoPrice: number | null
  /** Inactive: picked, but visitors do not see it. */
  status: ProductStatus
}

/** The whole page, as published (PUT replaces the previous page). */
export interface SaveHomepageInput {
  sections: HomepageSection[]
  slides: {
    imageId: number
    /** The slide's images in order (2 or 3 for a collage). */
    imageIds: number[]
    title: string | null
    text: string | null
    buttonLabel: string | null
    linkType: HomepageLinkType | null
    linkCategoryId: number | null
    linkProductId: number | null
    textPosition: HomepageTextPosition
    imageFocus: HomepageImageFocus
  }[]
  featuredProductIds: number[]
}

export const homepageApi = {
  get: () => apiClient.get<HomepageEditor>('/store/homepage'),
  save: (input: SaveHomepageInput) =>
    apiClient.put<HomepageEditor>('/store/homepage', input),
  /** A copy of a product's photo, to use in a slide (the same photo returns the same copy). */
  copyProductPhoto: (productId: number) =>
    apiClient.post<HomepageImage>('/store/homepage/images/from-product', {
      productId,
    }),
  setAutomatic: (enabled: boolean) =>
    apiClient.put<HomepageEditor>('/store/homepage/automatic', { enabled }),
  uploadImage: (file: File) => {
    const form = new FormData()
    form.append('file', file, file.name)
    return apiClient.post<HomepageImage>('/store/homepage/images', form)
  },
}

export const homepageKeys = {
  editor: ['homepage', 'editor'] as const,
}

export function useHomepageEditor() {
  return useQuery({ queryKey: homepageKeys.editor, queryFn: homepageApi.get })
}

export function useHomepageMutations() {
  const queryClient = useQueryClient()
  return {
    save: useMutation({
      mutationFn: homepageApi.save,
      onSuccess: (page) => queryClient.setQueryData(homepageKeys.editor, page),
    }),
    uploadImage: useMutation({ mutationFn: homepageApi.uploadImage }),
    copyProductPhoto: useMutation({ mutationFn: homepageApi.copyProductPhoto }),
    setAutomatic: useMutation({
      mutationFn: homepageApi.setAutomatic,
      onSuccess: (page) => queryClient.setQueryData(homepageKeys.editor, page),
    }),
  }
}

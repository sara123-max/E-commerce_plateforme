/**
 * Home page (US-040, US-072, D55): what the storefront and the dashboard editor share. Mirrors the backend enums
 * (JSON as text).
 */
export type HomepageSectionType =
  'Slider' | 'FeaturedProducts' | 'Promotions' | 'NewArrivals'

export type HomepageLinkType =
  'Catalogue' | 'Promotions' | 'Category' | 'Product'

/** Where the title, text and button sit on a slide's image. */
export type HomepageTextPosition =
  'FarLeft' | 'Left' | 'Center' | 'Right' | 'FarRight'

export const textPositions: HomepageTextPosition[] = [
  'FarLeft',
  'Left',
  'Center',
  'Right',
  'FarRight',
]

export const textPositionLabels: Record<HomepageTextPosition, string> = {
  FarLeft: 'Tout à gauche',
  Left: 'À gauche',
  Center: 'Au centre',
  Right: 'À droite',
  FarRight: 'Tout à droite',
}

/** Which part of a slide's images stays visible when the banner crops them. */
export type HomepageImageFocus = 'Top' | 'Center' | 'Bottom'

export const imageFocuses: HomepageImageFocus[] = ['Top', 'Center', 'Bottom']

export const imageFocusLabels: Record<HomepageImageFocus, string> = {
  Top: 'Haut',
  Center: 'Centre',
  Bottom: 'Bas',
}

/** CSS object-position of each choice. */
export const imageFocusPositions: Record<HomepageImageFocus, string> = {
  Top: 'center top',
  Center: 'center center',
  Bottom: 'center bottom',
}

/** Where a slide button leads: always a page of the shop itself (never another website). */
export interface HomepageLink {
  type: HomepageLinkType
  categoryId: number | null
  productId: number | null
}

/** Same limits as the server (HomepageRules, D55). Checked here only to answer faster. */
export const HOMEPAGE_RULES = {
  maxSlides: 5,
  /** One image, or a collage of 2 or 3 images side by side. */
  maxImagesPerSlide: 3,
  maxFeaturedProducts: 12,
  automaticSectionSize: 8,
  titleMaxLength: 80,
  textMaxLength: 200,
  buttonMaxLength: 30,
} as const

/** The page of a shop that never published its home page (automatic page, D23). */
export const DEFAULT_SECTIONS: HomepageSectionType[] = [
  'Slider',
  'FeaturedProducts',
  'NewArrivals',
  'Promotions',
]

export const sectionLabels: Record<HomepageSectionType, string> = {
  Slider: 'Bannière (slider)',
  FeaturedProducts: 'Produits vedettes',
  Promotions: 'Promotions',
  NewArrivals: 'Nouveautés',
}

export const sectionDescriptions: Record<HomepageSectionType, string> = {
  Slider:
    'Vos images en grand, avec un titre et un bouton. Sans diapositive : la bannière automatique.',
  FeaturedProducts: `Jusqu'à ${HOMEPAGE_RULES.maxFeaturedProducts} produits choisis par vous, dans votre ordre.`,
  Promotions: `Automatique : vos produits en promotion, les plus récents d'abord (${HOMEPAGE_RULES.automaticSectionSize} au maximum).`,
  NewArrivals: `Automatique : vos ${HOMEPAGE_RULES.automaticSectionSize} produits les plus récents.`,
}

export const linkTypeLabels: Record<HomepageLinkType, string> = {
  Catalogue: 'Tout le catalogue',
  Promotions: 'Les promotions',
  Category: 'Une catégorie',
  Product: 'Un produit',
}

/** Address of a slide button on the storefront. */
export function homepageLinkHref(link: HomepageLink): string {
  switch (link.type) {
    case 'Promotions':
      return '/products?onSale=true'
    case 'Category':
      return link.categoryId
        ? `/products?categoryId=${link.categoryId}`
        : '/products'
    case 'Product':
      return link.productId ? `/products/${link.productId}` : '/products'
    default:
      return '/products'
  }
}

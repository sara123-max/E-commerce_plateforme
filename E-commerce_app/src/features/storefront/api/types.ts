/** Public storefront data (API: /api/v1/storefront). Only what a visitor may see. */

export interface StorefrontInfo {
  name: string
  subdomain: string
  description: string | null
  logoUrl: string | null
  phone: string | null
  email: string | null
  address: string | null
  currency: string
}

export interface PublicCategory {
  id: number
  name: string
  parentId: number | null
  /** Products on sale in this category (not counting sub-categories). */
  productCount: number
}

export interface PublicProductListItem {
  id: number
  name: string
  shortDescription: string | null
  price: number
  promoPrice: number | null
  categoryId: number | null
  categoryName: string | null
  imageUrl: string | null
  inStock: boolean
  hasVariants: boolean
}

export interface PublicImage {
  url: string
  thumbnailUrl: string
  width: number
  height: number
}

export interface PublicVariant {
  id: number
  label: string
  size: string | null
  color: string | null
  material: string | null
  /** Price paid for this variant. */
  price: number
  /** Units that can still be ordered (D22). */
  available: number
}

export interface PublicProduct {
  id: number
  name: string
  shortDescription: string | null
  description: string | null
  price: number
  promoPrice: number | null
  categoryId: number | null
  categoryName: string | null
  images: PublicImage[]
  variants: PublicVariant[]
  available: number
}

export type PublicProductSort = 'Newest' | 'PriceAsc' | 'PriceDesc' | 'Name'

export interface PublicProductFilters {
  page?: number
  pageSize?: number
  search?: string
  categoryId?: number
  minPrice?: number
  maxPrice?: number
  onSale?: boolean
  inStock?: boolean
  sort?: PublicProductSort
}

export type DeliveryType =
  'HomeDelivery' | 'StorePickup' | 'RelayPoint' | 'Express'

export interface PublicDeliveryMethod {
  id: number
  name: string
  description: string | null
  type: DeliveryType
  fee: number
  /** Order subtotal from which delivery is free; null = never. */
  freeShippingThreshold: number | null
  /** Governorates this method delivers to. */
  governorates: string[]
  /** "2 à 4 jours", built by the server from the delay in days. */
  estimatedDelay: string | null
}

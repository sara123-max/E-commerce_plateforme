import type { StatusTone } from '@/components/shared/StatusPill'
import type { ProductSort, ProductStatus, StockLevel } from './products-api'

export const statusLabels: Record<ProductStatus, string> = {
  Active: 'Actif',
  Inactive: 'Inactif',
}

export const statusTones: Record<ProductStatus, StatusTone> = {
  Active: 'success',
  Inactive: 'danger',
}

export const stockLevelLabels: Record<StockLevel, string> = {
  InStock: 'En stock',
  Low: 'Stock faible',
  OutOfStock: 'Rupture',
}

export const stockLevelTones: Record<StockLevel, StatusTone> = {
  InStock: 'success',
  Low: 'warning',
  OutOfStock: 'danger',
}

export const sortLabels: Record<ProductSort, string> = {
  Newest: 'Plus récents',
  Name: 'Nom (A → Z)',
  PriceAsc: 'Prix croissant',
  PriceDesc: 'Prix décroissant',
  StockAsc: 'Stock le plus bas',
}

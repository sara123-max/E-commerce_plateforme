import { useOutletContext } from 'react-router'
import type { StorefrontInfo } from '../api/types'

/** The shop of the page, loaded once by the storefront layout. */
export function useShop(): StorefrontInfo {
  return useOutletContext<StorefrontInfo>()
}

/** Width of the storefront content (Figma: 1240 px wide grid). */
export const shopContainer = 'mx-auto w-full max-w-7xl px-4 md:px-6'

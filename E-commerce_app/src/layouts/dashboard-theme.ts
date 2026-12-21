import { useCallback, useState } from 'react'

/** Colour themes of the merchant dashboard (D54). Blue is the default. */
export type DashboardTheme = 'blue' | 'grey'

export const dashboardThemeLabels: Record<DashboardTheme, string> = {
  blue: 'Bleu',
  grey: 'Gris',
}

const STORAGE_KEY = 'tunishop.dashboard-theme'

/** The theme saved in this browser (a light convenience: it may be missing, then blue). */
export function readDashboardTheme(): DashboardTheme {
  try {
    return window.localStorage.getItem(STORAGE_KEY) === 'grey' ? 'grey' : 'blue'
  } catch {
    return 'blue'
  }
}

export function useDashboardTheme() {
  const [theme, setTheme] = useState<DashboardTheme>(readDashboardTheme)
  const choose = useCallback((next: DashboardTheme) => {
    setTheme(next)
    try {
      window.localStorage.setItem(STORAGE_KEY, next)
    } catch {
      // Storage unavailable (private mode…): the choice lasts for this visit only.
    }
  }, [])
  return [theme, choose] as const
}

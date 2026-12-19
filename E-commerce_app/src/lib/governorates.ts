/**
 * The 24 Tunisian governorates, spelled exactly as the API stores them (TunisianGovernorates.All on the server).
 * The server checks every value again: this list only feeds the merchant's zone picker.
 */
export const GOVERNORATES = [
  'Ariana',
  'Béja',
  'Ben Arous',
  'Bizerte',
  'Gabès',
  'Gafsa',
  'Jendouba',
  'Kairouan',
  'Kasserine',
  'Kébili',
  'Le Kef',
  'Mahdia',
  'La Manouba',
  'Médenine',
  'Monastir',
  'Nabeul',
  'Sfax',
  'Sidi Bouzid',
  'Siliana',
  'Sousse',
  'Tataouine',
  'Tozeur',
  'Tunis',
  'Zaghouan',
] as const

export interface GovernorateRegion {
  id: string
  name: string
  governorates: readonly string[]
}

const named: GovernorateRegion[] = [
  {
    id: 'grand-tunis',
    name: 'Grand Tunis',
    governorates: ['Tunis', 'Ariana', 'Ben Arous', 'La Manouba'],
  },
  {
    id: 'sahel',
    name: 'Sahel',
    governorates: ['Sousse', 'Monastir', 'Mahdia'],
  },
  { id: 'sfax', name: 'Sfax', governorates: ['Sfax'] },
]

/** Regions of the zone picker: a shortcut to select several governorates at once. */
export const GOVERNORATE_REGIONS: GovernorateRegion[] = [
  ...named,
  {
    id: 'others',
    name: 'Autres gouvernorats',
    governorates: GOVERNORATES.filter(
      (g) => !named.some((region) => region.governorates.includes(g))
    ),
  },
]

/** Short text for a set of governorates: "Toute la Tunisie", "Grand Tunis, Sfax", "Grand Tunis + 2"… */
export function describeZones(selected: readonly string[]): string {
  if (selected.length >= GOVERNORATES.length) return 'Toute la Tunisie'
  const chosen = new Set(selected)
  const parts: string[] = []
  const covered = new Set<string>()
  for (const region of named) {
    if (region.governorates.every((g) => chosen.has(g))) {
      parts.push(region.name)
      region.governorates.forEach((g) => covered.add(g))
    }
  }
  const rest = selected.filter((g) => !covered.has(g))
  if (parts.length === 0) {
    return rest.length <= 3 ? rest.join(', ') : `${rest.length} gouvernorats`
  }
  return rest.length === 0
    ? parts.join(', ')
    : `${parts.join(', ')} + ${rest.length}`
}

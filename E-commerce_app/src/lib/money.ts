/**
 * Money in Tunisian dinars (D14: 3 decimals, the millime). Shown as "89,900 DT".
 */
const formatter = new Intl.NumberFormat('fr-FR', {
  minimumFractionDigits: 3,
  maximumFractionDigits: 3,
})

export function formatPrice(amount: number): string {
  return `${formatter.format(amount)} DT`
}

/**
 * Reads an amount typed by the merchant: "89,9", "89.900", "1 250,5". Returns null for an empty
 * field and NaN when it is not a valid amount (more than 3 decimals, letters…).
 */
export function parseAmount(text: string): number | null {
  const cleaned = text.replace(/[\s\u00a0\u202f]/g, '').replace(',', '.')
  if (cleaned === '') return null
  return /^\d+(\.\d{1,3})?$/.test(cleaned) ? Number(cleaned) : Number.NaN
}

/** Value for an amount field: "89.9" → "89,900"; null → "". */
export function amountToText(amount: number | null | undefined): string {
  return amount === null || amount === undefined
    ? ''
    : amount.toFixed(3).replace('.', ',')
}

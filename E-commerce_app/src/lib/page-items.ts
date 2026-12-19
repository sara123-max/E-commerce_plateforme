/** Page numbers to show: always the first and last, the current one and its neighbours. */
export function pageItems(page: number, totalPages: number): (number | '…')[] {
  const pages = new Set(
    [1, totalPages, page - 1, page, page + 1].filter(
      (p) => p >= 1 && p <= totalPages
    )
  )
  const sorted = [...pages].sort((a, b) => a - b)
  return sorted.flatMap((p, i) =>
    i > 0 && p - sorted[i - 1] > 1 ? (['…', p] as const) : [p]
  )
}

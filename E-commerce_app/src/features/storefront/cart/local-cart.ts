import { useSyncExternalStore } from 'react'
import { getCurrentShop } from '../shop'

/**
 * The visitor's cart before login (D26), kept in the browser: product, variant and quantity ONLY —
 * never a price (prices and stock always come from the server). One cart per shop. Moved into the
 * customer's server cart at login.
 */
export interface LocalCartLine {
  productId: number
  variantId: number | null
  quantity: number
}

/** Same limits as the server cart (CartItem.MaxQuantity, Cart.MaxLines). */
export const MAX_QUANTITY = 99
export const MAX_LINES = 50

const EMPTY: LocalCartLine[] = []
let cache: { key: string; raw: string | null; lines: LocalCartLine[] } | null =
  null
const listeners = new Set<() => void>()

function storageKey() {
  return `tunishop.cart.${getCurrentShop()}`
}

function isLine(value: unknown): value is LocalCartLine {
  if (typeof value !== 'object' || value === null) return false
  const line = value as Record<string, unknown>
  return (
    Number.isInteger(line.productId) &&
    (line.productId as number) > 0 &&
    (line.variantId === null ||
      (Number.isInteger(line.variantId) && (line.variantId as number) > 0)) &&
    Number.isInteger(line.quantity) &&
    (line.quantity as number) >= 1 &&
    (line.quantity as number) <= MAX_QUANTITY
  )
}

/** Reads the stored cart; anything damaged or edited by hand is ignored. */
function read(): LocalCartLine[] {
  const key = storageKey()
  let raw: string | null
  try {
    raw = window.localStorage.getItem(key)
  } catch {
    raw = null
  }

  if (cache && cache.key === key && cache.raw === raw) {
    return cache.lines
  }

  let lines = EMPTY
  if (raw) {
    try {
      const parsed: unknown = JSON.parse(raw)
      lines = Array.isArray(parsed)
        ? parsed.filter(isLine).slice(0, MAX_LINES)
        : EMPTY
    } catch {
      lines = EMPTY
    }
  }

  cache = { key, raw, lines }
  return lines
}

function write(lines: LocalCartLine[]) {
  try {
    if (lines.length === 0) {
      window.localStorage.removeItem(storageKey())
    } else {
      window.localStorage.setItem(storageKey(), JSON.stringify(lines))
    }
  } catch {
    // Storage full or disabled (private mode): the cart simply is not kept.
  }
  listeners.forEach((listener) => listener())
}

const sameLine =
  (productId: number, variantId: number | null) => (line: LocalCartLine) =>
    line.productId === productId && line.variantId === variantId

export const localCart = {
  lines: read,

  /** Adds units (same product + variant = same line). Returns false when the cart is full. */
  add(productId: number, variantId: number | null, quantity: number): boolean {
    const lines = read()
    const existing = lines.find(sameLine(productId, variantId))
    if (existing) {
      write(
        lines.map((line) =>
          line === existing
            ? {
                ...line,
                quantity: Math.min(MAX_QUANTITY, line.quantity + quantity),
              }
            : line
        )
      )
      return true
    }

    if (lines.length >= MAX_LINES) return false
    write([
      ...lines,
      {
        productId,
        variantId,
        quantity: Math.min(MAX_QUANTITY, Math.max(1, quantity)),
      },
    ])
    return true
  },

  setQuantity(productId: number, variantId: number | null, quantity: number) {
    const clamped = Math.min(MAX_QUANTITY, Math.max(1, Math.trunc(quantity)))
    write(
      read().map((line) =>
        sameLine(productId, variantId)(line)
          ? { ...line, quantity: clamped }
          : line
      )
    )
  },

  remove(productId: number, variantId: number | null) {
    write(read().filter((line) => !sameLine(productId, variantId)(line)))
  },

  clear() {
    write([])
  },

  subscribe(listener: () => void) {
    listeners.add(listener)
    // Another tab of the same shop changed the cart.
    const onStorage = (event: StorageEvent) => {
      if (event.key === null || event.key === storageKey()) listener()
    }
    window.addEventListener('storage', onStorage)
    return () => {
      listeners.delete(listener)
      window.removeEventListener('storage', onStorage)
    }
  },
}

/** The browser cart, re-rendered on every change (this tab or another). */
export function useLocalCart(): LocalCartLine[] {
  return useSyncExternalStore(localCart.subscribe, localCart.lines, () => EMPTY)
}

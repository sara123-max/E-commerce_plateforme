import { describe, expect, it } from 'vitest'
import { pageItems } from './page-items'

describe('page numbers', () => {
  it('shows every page when there are few', () => {
    expect(pageItems(1, 3)).toEqual([1, 2, 3])
  })

  it('keeps the first, last and neighbouring pages around gaps', () => {
    expect(pageItems(1, 40)).toEqual([1, 2, '…', 40])
    expect(pageItems(10, 40)).toEqual([1, '…', 9, 10, 11, '…', 40])
    expect(pageItems(40, 40)).toEqual([1, '…', 39, 40])
  })
})

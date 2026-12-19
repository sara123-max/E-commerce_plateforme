import { describe, expect, it } from 'vitest'
import type { Category } from './categories-api'
import {
  buildCategoryTree,
  categoryPath,
  flattenCategoryTree,
  selfAndDescendantIds,
} from './category-tree'

const category = (
  id: number,
  name: string,
  parentId: number | null = null
): Category => ({ id, name, parentId, productCount: 0, childCount: 0 })

const shop = [
  category(1, 'Homme'),
  category(2, 'Femme'),
  category(3, 'Robes', 2),
  category(4, 'Été', 3),
  category(5, 'Chaussures', 2),
  category(6, 'accessoires'),
]

describe('category tree', () => {
  it('nests sub-categories under their parent, each level sorted by name', () => {
    const flat = flattenCategoryTree(buildCategoryTree(shop))

    expect(flat.map((c) => [c.name, c.depth])).toEqual([
      ['accessoires', 0],
      ['Femme', 0],
      ['Chaussures', 1],
      ['Robes', 1],
      ['Été', 2],
      ['Homme', 0],
    ])
  })

  it('shows a category whose parent is missing at the top level', () => {
    const tree = buildCategoryTree([category(9, 'Orpheline', 42)])

    expect(tree.map((c) => c.name)).toEqual(['Orpheline'])
  })

  it('finds a category and everything below it', () => {
    expect([...selfAndDescendantIds(shop, 2)].sort()).toEqual([2, 3, 4, 5])
    expect([...selfAndDescendantIds(shop, 1)]).toEqual([1])
  })

  it('writes the full path of a category', () => {
    expect(categoryPath(shop, 4)).toBe('Femme › Robes › Été')
    expect(categoryPath(shop, 1)).toBe('Homme')
  })
})

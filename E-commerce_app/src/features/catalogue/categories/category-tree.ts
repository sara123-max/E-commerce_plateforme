import type { Category } from './categories-api'

/** Same limit as the server (CatalogueRules.MaxCategoryDepth): 5 levels. */
export const MAX_CATEGORY_DEPTH = 5

export interface CategoryNode extends Category {
  /** 0 = top-level category. */
  depth: number
  children: CategoryNode[]
}

const byName = (a: Category, b: Category) =>
  a.name.localeCompare(b.name, 'fr', { sensitivity: 'base' })

/** Builds the tree from the flat list, each level sorted by name. */
export function buildCategoryTree(categories: Category[]): CategoryNode[] {
  const ids = new Set(categories.map((c) => c.id))
  const childrenOf = new Map<number | null, Category[]>()

  for (const category of categories) {
    // A parent that is not in the list (should not happen) makes it a top-level category.
    const parent =
      category.parentId !== null && ids.has(category.parentId)
        ? category.parentId
        : null
    childrenOf.set(parent, [...(childrenOf.get(parent) ?? []), category])
  }

  const visited = new Set<number>()
  const build = (parentId: number | null, depth: number): CategoryNode[] =>
    (childrenOf.get(parentId) ?? [])
      .filter((c) => !visited.has(c.id))
      .sort(byName)
      .map((category) => {
        visited.add(category.id)
        return { ...category, depth, children: build(category.id, depth + 1) }
      })

  return build(null, 0)
}

/** The tree as a list, parents before their children (for display and <select> options). */
export function flattenCategoryTree(nodes: CategoryNode[]): CategoryNode[] {
  return nodes.flatMap((node) => [node, ...flattenCategoryTree(node.children)])
}

/** A category and every category below it (they cannot become its parent). */
export function selfAndDescendantIds(
  categories: Category[],
  id: number
): Set<number> {
  const result = new Set([id])
  let added = true
  while (added) {
    added = false
    for (const category of categories) {
      if (
        category.parentId !== null &&
        result.has(category.parentId) &&
        !result.has(category.id)
      ) {
        result.add(category.id)
        added = true
      }
    }
  }
  return result
}

/** "Femme › Robes › Été": full path of a category, for lists and selectors. */
export function categoryPath(categories: Category[], id: number): string {
  const byId = new Map(categories.map((c) => [c.id, c]))
  const names: string[] = []
  const seen = new Set<number>()
  let current = byId.get(id)
  while (current && !seen.has(current.id)) {
    seen.add(current.id)
    names.unshift(current.name)
    current = current.parentId === null ? undefined : byId.get(current.parentId)
  }
  return names.join(' › ')
}

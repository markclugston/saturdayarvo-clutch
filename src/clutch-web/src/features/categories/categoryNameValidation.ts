// The browser copy of the category name rules (CategoryNameValidator and CategoryNodeService on
// the server). The server enforces them again.
import type { CategoryNode } from '@/lib/api/schemas'
import { nameKey } from '@/lib/nameKey'
import { trimLikeServer } from '@/lib/serverText'

export const maximumNameLength = 100

/** The names a name must differ from: those under the parent, leaving out the item being renamed. */
export function siblingNames(
  nodes: CategoryNode[],
  parentId: string | null,
  renamedId?: string,
): string[] {
  return nodes
    .filter((node) => node.parentId === parentId && node.id !== renamedId)
    .map((node) => node.name)
}

export function validateCategoryName(name: string, siblings: string[]): string | undefined {
  const trimmed = trimLikeServer(name)
  if (trimmed === '' || trimmed.length > maximumNameLength) {
    return 'Enter a name of 1 to 100 characters'
  }

  const compared = nameKey(trimmed)
  return siblings.some((sibling) => nameKey(sibling) === compared)
    ? 'Another item in the same place already has this name'
    : undefined
}

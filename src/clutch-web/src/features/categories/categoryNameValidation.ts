// The browser copy of the category name rules (CategoryNameValidator and CategoryNodeService on
// the server). The server enforces them again.
import type { CategoryNode } from '@/lib/api/schemas'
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

  const compared = upperLikeServer(trimmed)
  return siblings.some((sibling) => upperLikeServer(sibling) === compared)
    ? 'Another item in the same place already has this name'
    : undefined
}

// The server ignores case one character at a time (OrdinalIgnoreCase): a character never becomes
// several, and the dotless i and long s are not an i or an s.
function upperLikeServer(value: string): string {
  return Array.from(value, (character) => {
    const upper = character.toUpperCase()
    return character === 'ı' || character === 'ſ' || upper.length !== character.length
      ? character
      : upper
  }).join('')
}

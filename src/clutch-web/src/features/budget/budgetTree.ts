import type { BudgetCategory, BudgetReview } from '@/lib/api/schemas'
import { cents } from './format'

/** The Unallocated row's key in a category selection and in the transaction query. */
export const UNALLOCATED = 'unallocated'

export type OverviewRow = {
  /** A category id, or `unallocated`. */
  id: string
  name: string
  count: number
  total: string
}

export type BreakdownEntry = OverviewRow & {
  /** The parent's own spend, shown as "{Name} (Direct)"; it cannot be opened. */
  direct: boolean
}

export type PathPart = { id: string, name: string }

/** The sum of decimal amounts, exactly, to two decimal places. */
export function sumAmounts(amounts: string[]): string {
  const total = amounts.reduce((sum, amount) => sum + cents(amount), 0n)
  const text = total.toString().padStart(3, '0')
  return `${text.slice(0, -2)}.${text.slice(-2)}`
}

export function findCategory(summary: BudgetReview, id: string): BudgetCategory | undefined {
  return summary.categories.find((category) => category.id === id)
}

/** Every top-level category, then Unallocated (FR-004). */
export function overviewRows(summary: BudgetReview): OverviewRow[] {
  return [
    ...summary.categories
      .filter((category) => category.parentId === null)
      .map(({ id, name, count, total }) => ({ id, name, count, total })),
    {
      id: UNALLOCATED,
      name: 'Unallocated',
      count: summary.unallocated.count,
      total: summary.unallocated.total,
    },
  ]
}

/** The path from the top level down to the category, or null when it is not in the summary. */
export function categoryPath(summary: BudgetReview, id: string): PathPart[] | null {
  const byId = new Map(summary.categories.map((category) => [category.id, category]))
  const path: PathPart[] = []
  let current = byId.get(id)
  if (!current) {
    return null
  }
  while (current) {
    path.unshift({ id: current.id, name: current.name })
    current = current.parentId === null ? undefined : byId.get(current.parentId)
  }
  return path
}

/** The allocation text of a transaction: "Food > Groceries", or "Unallocated". */
export function allocationText(summary: BudgetReview, categoryId: string | null): string {
  const path = categoryId === null ? null : categoryPath(summary, categoryId)
  return path ? path.map((part) => part.name).join(' > ') : 'Unallocated'
}

/** The direct children of a category, led by its own spend when it has any (FR-009). */
export function breakdownEntries(summary: BudgetReview, id: string): BreakdownEntry[] {
  const parent = findCategory(summary, id)
  if (!parent) {
    return []
  }
  const children = summary.categories.filter((category) => category.parentId === id)
  if (children.length === 0) {
    return []
  }
  const entries: BreakdownEntry[] = children.map(({ id: childId, name, count, total }) => (
    { id: childId, name, count, total, direct: false }
  ))
  if (parent.ownCount > 0) {
    entries.unshift({
      id: parent.id,
      name: `${parent.name} (Direct)`,
      count: parent.ownCount,
      total: parent.ownTotal,
      direct: true,
    })
  }
  return entries
}

/** Every category in tree order, for the destination picker. */
export function pickerOptions(summary: BudgetReview): { id: string | null, name: string, depth: number }[] {
  return [
    { id: null, name: 'Unallocated', depth: 0 },
    ...summary.categories.map(({ id, name, depth }) => ({ id, name, depth })),
  ]
}

export type PickerOption = {
  /** null is Unallocated. */
  id: string | null
  name: string
  depth: number
  /** True when the option's own name matches the filter; false for a parent listed for context. */
  match: boolean
}

/** The picker options whose name matches the filter, each beneath all of its parents (076 FR-001). */
export function filterPickerOptions(summary: BudgetReview, filter: string): PickerOption[] {
  const needle = filter.trim().toLowerCase()
  const options = pickerOptions(summary).map((option) => (
    { ...option, match: option.name.toLowerCase().includes(needle) }
  ))
  const listed = new Set(options.flatMap(({ id, match }) => (
    match && id !== null ? categoryPath(summary, id)?.map((part) => part.id) ?? [] : []
  )))
  return options.filter(({ id, match }) => match || (id !== null && listed.has(id)))
}

export type CategoryTone = 'success' | 'info' | 'warning' | 'neutral'

const CATEGORY_TONES: CategoryTone[] = ['success', 'info', 'warning']

/**
 * The colour of a category's pill: its top-level category's position among the top-level categories picks
 * one of the status tones, so a whole branch shares a colour. Unallocated is neutral.
 */
export function categoryTone(summary: BudgetReview, categoryId: string | null): CategoryTone {
  const path = categoryId === null ? null : categoryPath(summary, categoryId)
  const topLevel = path?.[0]
  if (!topLevel) {
    return 'neutral'
  }
  const roots = summary.categories.filter((category) => category.parentId === null)
  const index = roots.findIndex((category) => category.id === topLevel.id)
  return CATEGORY_TONES[Math.max(index, 0) % CATEGORY_TONES.length] ?? 'neutral'
}

import { describe, expect, it } from 'vitest'
import type { BudgetReview } from '@/lib/api/schemas'
import {
  allocationText,
  breakdownEntries,
  categoryPath,
  categoryTone,
  filterPickerOptions,
  overviewRows,
  pickerOptions,
  sumAmounts,
  UNALLOCATED,
} from './budgetTree'
import { sampleSummary as summary } from './testSupport'

describe('overviewRows', () => {
  it('lists every top-level category, including zero totals, then Unallocated', () => {
    expect(overviewRows(summary)).toEqual([
      { id: 'food', name: 'Food', count: 7, total: '135.50' },
      { id: 'home', name: 'Home', count: 0, total: '0.00' },
      { id: UNALLOCATED, name: 'Unallocated', count: 4, total: '210.00' },
    ])
  })
})

describe('sumAmounts', () => {
  it('adds exactly to two decimal places', () => {
    expect(sumAmounts(['135.50', '0.00', '210.00'])).toBe('345.50')
    expect(sumAmounts(['0.10', '0.20'])).toBe('0.30')
    expect(sumAmounts([])).toBe('0.00')
    expect(sumAmounts(['0.05'])).toBe('0.05')
  })
})

describe('categoryPath', () => {
  it('runs from the top level to the category', () => {
    expect(categoryPath(summary, 'produce')?.map((part) => part.name)).toEqual(['Food', 'Groceries', 'Produce'])
    expect(categoryPath(summary, 'food')?.map((part) => part.id)).toEqual(['food'])
  })

  it('is null for a category the summary lacks', () => {
    expect(categoryPath(summary, 'missing')).toBeNull()
  })
})

describe('allocationText', () => {
  it('names the path or Unallocated', () => {
    expect(allocationText(summary, 'groceries')).toBe('Food > Groceries')
    expect(allocationText(summary, null)).toBe('Unallocated')
    expect(allocationText(summary, 'missing')).toBe('Unallocated')
  })
})

describe('breakdownEntries', () => {
  it('leads with the parent\'s own spend as a Direct entry when it has any', () => {
    expect(breakdownEntries(summary, 'food')).toEqual([
      { id: 'food', name: 'Food (Direct)', count: 1, total: '10.00', direct: true },
      { id: 'groceries', name: 'Groceries', count: 6, total: '125.50', direct: false },
    ])
  })

  it('adds up to the category total (SC-005)', () => {
    const entries = breakdownEntries(summary, 'groceries')
    expect(entries.map((entry) => entry.name)).toEqual(['Groceries (Direct)', 'Produce'])
    expect(sumAmounts(entries.map((entry) => entry.total))).toBe('125.50')
  })

  it('has no Direct entry when the parent has no own spend', () => {
    const noOwn: BudgetReview = {
      ...summary,
      categories: summary.categories.map((item) => item.id === 'food'
        ? { ...item, ownCount: 0, ownTotal: '0.00' }
        : item),
    }
    expect(breakdownEntries(noOwn, 'food').map((entry) => entry.direct)).toEqual([false])
  })

  it('is empty for a category without children', () => {
    expect(breakdownEntries(summary, 'produce')).toEqual([])
    expect(breakdownEntries(summary, 'missing')).toEqual([])
  })
})

describe('pickerOptions', () => {
  it('puts Unallocated first, then every category in tree order', () => {
    expect(pickerOptions(summary).map((option) => option.name)).toEqual([
      'Unallocated', 'Food', 'Groceries', 'Produce', 'Home',
    ])
    expect(pickerOptions(summary)[0]?.id).toBeNull()
  })
})

describe('filterPickerOptions', () => {
  const node = (id: string, parentId: string | null, name: string, depth: number): BudgetReview['categories'][number] => (
    { id, parentId, name, depth, ownTotal: '0.00', ownCount: 0, total: '0.00', count: 0, budget: null }
  )
  // Two groups with same-named categories, a shared parent of two matches and a match with a child.
  const groups: BudgetReview = {
    ...summary,
    categories: [
      node('food', null, 'Food', 0),
      node('groceries', 'food', 'Groceries', 1),
      node('produce', 'groceries', 'Produce', 2),
      node('proteins', 'groceries', 'Proteins', 2),
      node('dining', 'food', 'Dining', 1),
      node('home', null, 'Home', 0),
      node('garden', 'home', 'Garden', 1),
      node('garden-produce', 'garden', 'Produce', 2),
      node('tools', 'garden-produce', 'Tools', 3),
    ],
  }
  const listed = (filter: string) => filterPickerOptions(groups, filter)
    .map(({ id, depth, match }) => [id, depth, match])

  it('lists a nested match beneath its whole chain, in order and at each level (scenario 1)', () => {
    expect(filterPickerOptions(summary, 'Produce')).toEqual([
      { id: 'food', name: 'Food', depth: 0, match: false },
      { id: 'groceries', name: 'Groceries', depth: 1, match: false },
      { id: 'produce', name: 'Produce', depth: 2, match: true },
    ])
  })

  it('lists shared parents once, above both matches (scenario 2)', () => {
    expect(listed('pro')).toEqual([
      ['food', 0, false], ['groceries', 1, false], ['produce', 2, true], ['proteins', 2, true],
      ['home', 0, false], ['garden', 1, false], ['garden-produce', 2, true],
    ])
  })

  it('lists each same-named match under its own group, in the usual order (scenario 3, SC-002)', () => {
    expect(listed('produce')).toEqual([
      ['food', 0, false], ['groceries', 1, false], ['produce', 2, true],
      ['home', 0, false], ['garden', 1, false], ['garden-produce', 2, true],
    ])
  })

  it('does not list subcategories only because their parent matches (scenario 4)', () => {
    expect(listed('garden')).toEqual([['home', 0, false], ['garden', 1, true]])
  })

  it('lists a matching parent and its matching subcategory once each', () => {
    expect(listed('oo')).toEqual([
      ['food', 0, true], ['home', 0, false], ['garden', 1, false], ['garden-produce', 2, false], ['tools', 3, true],
    ])
  })

  it('lists a matching Unallocated first, with no parent', () => {
    expect(filterPickerOptions(groups, 'unalloc')).toEqual([{ id: null, name: 'Unallocated', depth: 0, match: true }])
    expect(listed('o')[0]).toEqual([null, 0, true])
  })

  it('lists nothing when nothing matches', () => {
    expect(filterPickerOptions(groups, 'zzz')).toEqual([])
  })

  it('ignores case and surrounding spaces', () => {
    expect(listed('  PRODUCE ')).toEqual(listed('produce'))
  })

  it('lists every option as a match for an empty or blank filter', () => {
    const all = pickerOptions(groups).map((option) => ({ ...option, match: true }))
    expect(filterPickerOptions(groups, '')).toEqual(all)
    expect(filterPickerOptions(groups, '   ')).toEqual(all)
  })
})

describe('categoryTone', () => {
  it('colours a branch by its top-level category and Unallocated neutral', () => {
    const roots = summary.categories.filter((category) => category.parentId === null)
    const child = summary.categories.find((category) => category.parentId === roots[0]?.id)
    expect(categoryTone(summary, null)).toBe('neutral')
    expect(categoryTone(summary, roots[0]!.id)).toBe('success')
    expect(categoryTone(summary, child!.id)).toBe('success')
    expect(categoryTone(summary, roots[1]!.id)).toBe('info')
  })
})

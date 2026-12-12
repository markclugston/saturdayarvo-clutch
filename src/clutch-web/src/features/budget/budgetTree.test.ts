import { describe, expect, it } from 'vitest'
import type { BudgetReview } from '@/lib/api/schemas'
import {
  allocationText,
  breakdownEntries,
  categoryPath,
  categoryTone,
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

import { describe, expect, it } from 'vitest'
import type { BalanceSheetLine } from '@/lib/api/schemas'
import { topLines } from './topLines'

const lines = (count: number): BalanceSheetLine[] =>
  Array.from({ length: count }, (_, index) => ({ kind: 'asset', name: `Line ${index + 1}`, amount: `${1000 - index * 100}.50` }))

describe('topLines', () => {
  it('keeps every line up to six, without an Other', () => {
    expect(topLines(lines(6)).map((line) => line.name)).toEqual(lines(6).map((line) => line.name))
    expect(topLines([])).toEqual([])
  })

  it('shows the 5 largest and an Other adding up the rest above six', () => {
    const shown = topLines(lines(9))

    expect(shown).toHaveLength(6)
    expect(shown.slice(0, 5).map((line) => line.name)).toEqual(['Line 1', 'Line 2', 'Line 3', 'Line 4', 'Line 5'])
    // 500.50 + 400.50 + 300.50 + 200.50
    expect(shown[5]).toEqual({ kind: 'other', name: 'Other', amount: '1402.00' })
  })

  it('keeps the currency decimals, including none', () => {
    const yen = Array.from({ length: 7 }, (_, index) => ({ kind: 'asset' as const, name: `Y${index}`, amount: String(700 - index * 100) }))

    expect(topLines(yen)[5]!.amount).toBe('300')
  })
})

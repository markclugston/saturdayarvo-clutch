import { describe, expect, it } from 'vitest'
import type { BalanceSheetLine } from '@/lib/api/schemas'
import { allocationSegments, MAX_SEGMENTS } from './allocationSegments'

const line = (name: string, amount: string): BalanceSheetLine => ({ kind: 'asset', id: '00000000-0000-4000-8000-000000000001', name, amount })

/** Amounts of n assets from largest to smallest. */
const assets = (amounts: string[]) => amounts.map((amount, index) => line(`Asset ${index + 1}`, amount))

describe('allocationSegments', () => {
  it('gives one segment per asset, largest first, numbered from 1 with its share', () => {
    const segments = allocationSegments(assets(['6800.00', '1700.00', '900.00', '300.00', '200.00', '100.00']), '10000.00')

    expect(MAX_SEGMENTS).toBe(6)
    expect(segments.map((segment) => segment.name)).toEqual(
      ['Asset 1', 'Asset 2', 'Asset 3', 'Asset 4', 'Asset 5', 'Asset 6'],
    )
    expect(segments.map((segment) => segment.share)).toEqual(['68%', '17%', '9%', '3%', '2%', '1%'])
    expect(segments.map((segment) => segment.index)).toEqual([1, 2, 3, 4, 5, 6])
    expect(segments.map((segment) => segment.fraction)).toEqual([0.68, 0.17, 0.09, 0.03, 0.02, 0.01])
  })

  it('drops an asset with no value', () => {
    const segments = allocationSegments(assets(['500.00', '0.00', '0.00']), '500.00')

    expect(segments.map((segment) => segment.name)).toEqual(['Asset 1'])
  })

  it('keeps the order it is given, as the list is already largest first', () => {
    const segments = allocationSegments([line('Small', '10.00'), line('Large', '90.00')], '100.00')

    expect(segments.map((segment) => segment.name)).toEqual(['Small', 'Large'])
  })

  it('groups the rest into Other above six assets: the five largest, then Other in the sixth colour', () => {
    const segments = allocationSegments(
      assets(['5000.00', '2000.00', '1000.00', '800.00', '600.00', '400.01', '199.99']),
      '10000.00',
    )

    expect(segments).toHaveLength(6)
    expect(segments.slice(0, 5).map((segment) => segment.name))
      .toEqual(['Asset 1', 'Asset 2', 'Asset 3', 'Asset 4', 'Asset 5'])
    expect(segments[5]).toMatchObject({ name: 'Other', amount: '600.00', share: '6%', index: 6 })
  })

  it('never makes an Other of one asset', () => {
    const segments = allocationSegments(assets(['100.00', '90.00', '80.00', '70.00', '60.00', '50.00']), '450.00')

    expect(segments.map((segment) => segment.name)).not.toContain('Other')
    expect(segments).toHaveLength(6)
  })

  it('adds the combined amount in minor units without rounding error', () => {
    const segments = allocationSegments(
      assets(['100', '90', '80', '70', '60', '0.10', '0.20'].map((amount) => (amount.includes('.') ? amount : `${amount}.00`))),
      '400.30',
    )

    expect(segments[5]).toMatchObject({ name: 'Other', amount: '0.30' })
  })

  it('works with a currency that has no minor units', () => {
    const segments = allocationSegments(assets(['700', '300']), '1000')

    expect(segments.map((segment) => segment.share)).toEqual(['70%', '30%'])
  })

  it('has no segments when no asset has value', () => {
    expect(allocationSegments(assets(['0.00']), '0.00')).toEqual([])
    expect(allocationSegments([], '0.00')).toEqual([])
  })
})

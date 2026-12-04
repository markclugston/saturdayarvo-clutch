import { describe, expect, it } from 'vitest'
import { changeStatus, netPositionChange } from './netPositionChange'

describe('changeStatus', () => {
  it.each([
    ['1.00', 'up', 'success', 'Increase'],
    ['-1.00', 'up', 'danger', 'Decrease'],
    ['1.00', 'down', 'danger', 'Increase'],
    ['-1.00', 'down', 'success', 'Decrease'],
    ['0.00', 'up', 'warning', 'No change'],
    ['-0.00', 'down', 'warning', 'No change'],
  ] as const)('rates a change of %s when %s is good', (change, goodWhen, status, direction) => {
    expect(changeStatus(change, goodWhen)).toEqual({ status, direction })
  })
})

describe('netPositionChange', () => {
  it.each([
    ['842317.56', '794096.17', '48221.39', '+6.1%'],
    ['613102.18', '600663.41', '12438.77', '+2.1%'],
    ['229215.38', '193432.76', '35782.62', '+18.5%'],
    ['794096.17', '842317.56', '-48221.39', '−5.7%'],
    ['150.00', '150.00', '0.00', '0.0%'],
    // Binary floating point would give 0.19999999999999998.
    ['0.30', '0.10', '0.20', '+200.0%'],
    // Currencies without minor units keep none.
    ['5500', '5000', '500', '+10.0%'],
    ['-50.00', '-200.00', '150.00', '+75.0%'],
    ['-300.00', '-200.00', '-100.00', '−50.0%'],
    ['-50.00', '200.00', '-250.00', '−125.0%'],
  ])('compares %s with %s', (latest, prior, change, percentage) => {
    expect(netPositionChange(latest, prior)).toEqual({ change, percentage })
  })

  it('has no percentage when the previous amount is zero', () => {
    expect(netPositionChange('25.00', '0.00')).toEqual({ change: '25.00', percentage: undefined })
    expect(netPositionChange('0.00', '0.00')).toEqual({ change: '0.00', percentage: undefined })
  })

  it('treats minus zero as no change', () => {
    expect(netPositionChange('-0.00', '0.00').change).toBe('0.00')
    expect(netPositionChange('0.00', '-0.00').change).toBe('0.00')
  })

  it('shows a change too small to round without a sign on its percentage', () => {
    expect(netPositionChange('100000.01', '100000.00')).toEqual({ change: '0.01', percentage: '+0.0%' })
  })
})

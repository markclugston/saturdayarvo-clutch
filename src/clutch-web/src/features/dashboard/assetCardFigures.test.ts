import { describe, expect, it } from 'vitest'
import { assetCardFigures, wholeAmount } from './assetCardFigures'
import { assetNetPositionOf, specAsset } from './testSupport'

/** An asset with a valuation and a debt owed (a positive figure here). */
const owing = (value: string, debt: string) => assetNetPositionOf([], {
  latestValuation: { value, valuationDate: '2026-09-01' },
  debt: debt === '0.00' ? debt : `-${debt}`,
})

describe('assetCardFigures', () => {
  it('gives the spec figures', () => {
    expect(assetCardFigures(specAsset)).toEqual({
      cashInvested: '136356.00',
      debtAmount: '925815.00',
      valuation: '1594000.00',
      betterOffBy: '531829.00',
      better: true,
      equity: '668185.00',
      debtShare: 58,
      equityShare: 42,
      latestMonth: '2026-11',
    })
  })

  it('has no cash invested and no latest month without months', () => {
    expect(assetCardFigures(owing('1000.00', '0.00'))).toMatchObject({
      cashInvested: '0.00', latestMonth: null, betterOffBy: '1000.00',
    })
  })

  it('has no valuation figures without a valuation', () => {
    expect(assetCardFigures({ ...specAsset, latestValuation: null })).toMatchObject({
      cashInvested: '136356.00',
      debtAmount: '925815.00',
      valuation: null,
      betterOffBy: null,
      better: null,
      equity: null,
      debtShare: null,
      equityShare: null,
    })
  })

  it('is all equity for a $0 valuation without debt', () => {
    expect(assetCardFigures(owing('0.00', '0.00'))).toMatchObject({
      debtShare: 0, equityShare: 100, equity: '0.00', betterOffBy: '0.00', better: true,
    })
  })

  it('is all debt for a $0 valuation with debt', () => {
    expect(assetCardFigures(owing('0.00', '500.00'))).toMatchObject({
      debtShare: 100, equityShare: 0, equity: '-500.00', better: false,
    })
  })

  it.each([['1000.00', '0.00'], ['1500.00', '-500.00']])('is all debt when the debt is %s of 1000', (debt, equity) => {
    expect(assetCardFigures(owing('1000.00', debt))).toMatchObject({ debtShare: 100, equityShare: 0, equity })
  })

  it('keeps negative cash invested', () => {
    expect(assetCardFigures(assetNetPositionOf([['250.00', '250.00', '0.00']]))).toMatchObject({
      cashInvested: '-250.00', betterOffBy: '420250.00',
    })
  })

  it('adds amounts exactly, at the longest number of decimal places', () => {
    const asset = assetNetPositionOf([['-0.20', '0.00', '0.20']], {
      latestValuation: { value: '0.3', valuationDate: '2026-09-01' }, debt: '-0.10',
    })

    expect(assetCardFigures(asset)).toMatchObject({ betterOffBy: '0.00', better: true })
  })

  it.each([['5.00', 1], ['4.99', 0], ['995.00', 100]])('rounds a debt of %s in 1000 half up to %i%%', (debt, share) => {
    expect(assetCardFigures(owing('1000.00', debt))).toMatchObject({ debtShare: share, equityShare: 100 - share })
  })
})

describe('wholeAmount', () => {
  it.each([
    ['1.50', '$2'],
    ['1.49', '$1'],
    ['-1.50', '-$2'],
    ['-0.49', '$0'],
    ['136356.00', '$136,356'],
    ['7', '$7'],
  ])('shows %s as %s', (amount, shown) => {
    expect(wholeAmount(amount, 'AUD')).toBe(shown)
  })
})

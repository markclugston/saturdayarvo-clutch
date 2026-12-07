import { render, screen } from '@testing-library/react'
import { describe, expect, it } from 'vitest'
import { AssetFigures } from './AssetFigures'
import { assetNetPositionOf } from './testSupport'

describe('AssetFigures', () => {
  it('shows the latest value in the asset currency and its date', () => {
    render(<AssetFigures asset={assetNetPositionOf([])} />)

    expect(screen.getByText('Valuation')).toBeInTheDocument()
    expect(screen.getByTestId('asset-valuation')).toHaveTextContent('$420,000.00')
    expect(screen.getByText('1 Sep 2026')).toBeInTheDocument()
  })

  it('uses the asset currency', () => {
    render(<AssetFigures asset={assetNetPositionOf([], {
      currencyCode: 'JPY',
      debt: '0',
      latestValuation: { value: '5000', valuationDate: '2026-11-30' },
    })} />)

    expect(screen.getByTestId('asset-valuation')).toHaveTextContent(/5,000/)
    expect(screen.getByText('30 Nov 2026')).toBeInTheDocument()
  })

  it('says so when there is no valuation', () => {
    render(<AssetFigures asset={assetNetPositionOf([], { latestValuation: null })} />)

    const tile = screen.getByTestId('asset-valuation')
    expect(tile).toHaveTextContent('Valuation')
    expect(tile).toHaveTextContent('No valuation yet.')
    expect(tile).toHaveClass('bg-chart-forecast-tint')
  })

  it('shows the latest month outlay and a green net position when the valuation covers it', () => {
    render(<AssetFigures asset={assetNetPositionOf(
      [['-100000.00', '0.00', '100000.00'], ['-136356.48', '0.00', '36356.48']],
      { latestValuation: { value: '1594000.00', valuationDate: '2026-09-01' } },
    )} />)

    expect(screen.getByTestId('asset-outlay')).toHaveTextContent('-$136,356.48')
    const net = screen.getByTestId('asset-net-position')
    expect(net).toHaveTextContent('$1,457,643.52')
    expect(net).toHaveClass('bg-chart-actual-tint')
  })

  it('shows a red net position when the valuation does not cover the outlay', () => {
    render(<AssetFigures asset={assetNetPositionOf(
      [['-500000.00', '0.00', '500000.00']],
      { latestValuation: { value: '420000.00', valuationDate: '2026-09-01' } },
    )} />)

    const net = screen.getByTestId('asset-net-position')
    expect(net).toHaveTextContent('-$80,000.00')
    expect(net).toHaveClass('bg-danger-bg')
  })

  it('shows no net position without a valuation', () => {
    render(<AssetFigures asset={assetNetPositionOf([['-5.00', '0.00', '5.00']], { latestValuation: null })} />)

    expect(screen.getByTestId('asset-outlay')).toHaveTextContent('-$5.00')
    expect(screen.queryByTestId('asset-net-position')).not.toBeInTheDocument()
  })

  it('subtracts the debt from the valuation and the outlay in the net position', () => {
    render(<AssetFigures asset={assetNetPositionOf(
      [['-136356.48', '0.00', '136356.48']],
      { latestValuation: { value: '1594000.00', valuationDate: '2026-09-01' }, debt: '-200000.00' },
    )} />)

    expect(screen.getByTestId('asset-debt')).toHaveTextContent('-$200,000.00')
    expect(screen.getByTestId('asset-net-position')).toHaveTextContent('$1,257,643.52')
  })

  it('shows the debt before the net position', () => {
    render(<AssetFigures asset={assetNetPositionOf([])} />)

    const labels = screen.getAllByText(/^(Valuation|Outlay|Debt|Net Position)$/).map((label) => label.textContent)
    expect(labels).toEqual(['Valuation', 'Outlay', 'Debt', 'Net Position'])
    expect(screen.getByTestId('asset-debt')).toHaveTextContent('$0.00')
  })
})

import { render, screen, within } from '@testing-library/react'
import { describe, expect, it } from 'vitest'
import type { BalanceSheetLine } from '@/lib/api/schemas'
import { AssetAllocationCard } from './AssetAllocationCard'

const asset = (name: string, amount: string): BalanceSheetLine => ({ kind: 'asset', id: '00000000-0000-4000-8000-000000000001', name, amount })

const SIX = [
  asset('Property', '2574842.80'),
  asset('Superannuation', '654280.55'),
  asset('Shares', '340000.00'),
  asset('Savings', '113000.00'),
  asset('Gold', '38000.00'),
  asset('Art', '38000.00'),
]
const SIX_TOTAL = '3758123.35'

const segments = () => Array.from(document.querySelectorAll('[data-part="segment"]'))
const dots = () => Array.from(document.querySelectorAll('[data-part="legend-dot"]'))

describe('AssetAllocationCard', () => {
  it('shows the Asset Allocation title and the Total Assets compactly in the centre of the ring', () => {
    render(<AssetAllocationCard currencyCode="AUD" lines={SIX} total={SIX_TOTAL} />)

    const card = screen.getByTestId('asset-allocation')
    expect(within(card).getByRole('heading', { level: 2, name: 'Asset Allocation' })).toBeInTheDocument()
    const centre = document.querySelector('[data-part="centre"]')!
    expect(centre).toHaveTextContent('$3.76M')
    expect(centre).toHaveTextContent('Total Assets')
  })

  it('draws one segment per asset and lists each in the legend with its share, largest first', () => {
    render(<AssetAllocationCard currencyCode="AUD" lines={SIX} total={SIX_TOTAL} />)

    expect(segments()).toHaveLength(6)
    const legend = within(screen.getByRole('list', { name: 'Asset Allocation Legend' })).getAllByRole('listitem')
    expect(legend.map((item) => item.textContent)).toEqual([
      'Property69%', 'Superannuation17%', 'Shares9%', 'Savings3%', 'Gold1%', 'Art1%',
    ])
  })

  it('colours each segment and its legend dot with the same category colour, by index', () => {
    render(<AssetAllocationCard currencyCode="AUD" lines={SIX} total={SIX_TOTAL} />)

    segments().forEach((segment, position) => {
      expect(segment).toHaveClass(`stroke-chart-category-${position + 1}`)
    })
    dots().forEach((dot, position) => {
      expect(dot).toHaveClass(`bg-chart-category-${position + 1}`)
    })
  })

  it('groups the rest into Other in the sixth colour above six assets', () => {
    const seven = [...SIX.slice(0, 5), asset('Art', '20000.00'), asset('Wine', '18000.00')]
    render(<AssetAllocationCard currencyCode="AUD" lines={seven} total="3758123.35" />)

    expect(segments()).toHaveLength(6)
    const legend = within(screen.getByRole('list', { name: 'Asset Allocation Legend' })).getAllByRole('listitem')
    expect(legend.at(-1)).toHaveTextContent('Other1%')
    expect(segments().at(-1)).toHaveClass('stroke-chart-category-6')
    expect(dots().at(-1)).toHaveClass('bg-chart-category-6')
  })

  it('names the ring with each segment and its share', () => {
    render(<AssetAllocationCard currencyCode="AUD" lines={SIX} total={SIX_TOTAL} />)

    expect(screen.getByRole('img', {
      name: 'Asset Allocation: Property 69%, Superannuation 17%, Shares 9%, Savings 3%, Gold 1%, Art 1%',
    })).toBeInTheDocument()
  })

  it('shows no ring, only the message, when no asset has value', () => {
    render(<AssetAllocationCard currencyCode="AUD" lines={[asset('Property', '0.00')]} total="0.00" />)

    expect(screen.getByRole('heading', { level: 2, name: 'Asset Allocation' })).toBeInTheDocument()
    expect(screen.getByText('There are no assets with value to show.')).toHaveClass('text-fg-secondary')
    expect(screen.queryByRole('img')).not.toBeInTheDocument()
    expect(segments()).toHaveLength(0)
  })

  it('shows a single asset as a whole ring', () => {
    render(<AssetAllocationCard currencyCode="AUD" lines={[asset('Property', '500.00')]} total="500.00" />)

    expect(segments()).toHaveLength(1)
    expect(screen.getByRole('list', { name: 'Asset Allocation Legend' })).toHaveTextContent('Property100%')
  })
})

import { render, screen, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { describe, expect, it } from 'vitest'
import type { AssetNetPosition } from '@/lib/api/schemas'
import { AssetCard } from './AssetCard'
import { assetNetPositionOf, specAsset } from './testSupport'

const show = (asset: AssetNetPosition = specAsset) => render(<AssetCard asset={asset} />)
const part = (id: string) => screen.getByTestId(id)

/** Worse off by $20,000: nothing owed, $120,000 put into an asset worth $100,000. */
const worse = assetNetPositionOf([['-120000.00', '0.00', '120000.00']], {
  latestValuation: { value: '100000.00', valuationDate: '2026-09-01' },
})

const owing = (value: string, debt: string) => assetNetPositionOf([], {
  latestValuation: { value, valuationDate: '2026-09-01' }, debt,
})

describe('AssetCard header and figures', () => {
  it('heads the card with a hidden icon, the asset name and the as-of date', () => {
    const { container } = show()

    const title = screen.getByRole('heading', { level: 2, name: 'Gympie Property' })
    expect(title.nextElementSibling).toHaveTextContent('As at 30 Nov 2026')
    expect(container.querySelector('.lucide-house')).toHaveAttribute('aria-hidden', 'true')
  })

  it('says the user is better off, with the cash invested and the amount ahead', () => {
    show()

    expect(part('asset-badge')).toHaveTextContent('You Are Better Off')
    expect(part('asset-badge')).toHaveClass('text-success')
    expect(part('asset-badge').querySelector('.lucide-trending-up')).toBeInTheDocument()
    expect(part('asset-cash-invested')).toHaveTextContent('$136,356')
    expect(part('asset-cash-invested')).toHaveTextContent('Total contributed to date')
    const section = within(part('asset-better-off'))
    expect(section.getByRole('heading', { level: 3, name: 'Better Off By' })).toBeInTheDocument()
    expect(section.getByText('+$531,829')).toHaveClass('text-success')
    expect(section.getByText(
      'If you sold today (after repaying the loan), you would be $531,829 ahead of your total cash invested.',
    )).toBeInTheDocument()
  })

  it('says the user is worse off, and by how much', () => {
    show(worse)

    expect(part('asset-badge')).toHaveTextContent('You Are Worse Off')
    expect(part('asset-badge')).toHaveClass('text-danger')
    expect(part('asset-badge').querySelector('.lucide-trending-down')).toBeInTheDocument()
    const section = within(part('asset-better-off'))
    expect(section.getByRole('heading', { level: 3, name: 'Worse Off By' })).toBeInTheDocument()
    expect(section.getByText('−$20,000')).toHaveClass('text-danger')
    expect(section.getByText(/you would be \$20,000 behind your total cash invested\./)).toBeInTheDocument()
  })

  it('shows no badge and says there is no valuation without one', () => {
    show({ ...specAsset, latestValuation: null })

    expect(screen.queryByTestId('asset-badge')).not.toBeInTheDocument()
    expect(part('asset-better-off')).toHaveTextContent('Better Off By')
    expect(part('asset-better-off')).toHaveTextContent('No valuation yet.')
    expect(part('asset-ownership')).toHaveTextContent('No valuation yet.')
    expect(part('asset-cash-invested')).toHaveTextContent('$136,356')
  })

  it('shows $0 invested and no as-of date without months', () => {
    show(assetNetPositionOf([]))

    expect(part('asset-cash-invested')).toHaveTextContent('$0')
    expect(screen.queryByText(/As at \d/)).not.toBeInTheDocument()
  })
})

describe('AssetCard ownership structure', () => {
  const bar = () => within(part('asset-ownership')).getByRole('img')
  const widths = () => Array.from(bar().children).map((each) => (each as HTMLElement).style.width)

  it('splits the bar and the figures between debt and equity', () => {
    show()

    expect(bar()).toHaveAccessibleName('Debt 58%, Your Equity 42%')
    expect(widths()).toEqual(['58%', '42%'])
    expect(part('asset-ownership')).toHaveTextContent(/58%Debt\$925,815/)
    expect(part('asset-ownership')).toHaveTextContent(/42%Your Equity\$668,185/)
  })

  it('is all equity without debt', () => {
    show(owing('0.00', '0.00'))

    expect(widths()).toEqual(['0%', '100%'])
    expect(part('asset-ownership')).toHaveTextContent(/0%Debt\$0100%Your Equity\$0/)
  })

  it.each([
    ['0.00', '-500.00', '-$500'],
    ['1000.00', '-1500.00', '-$500'],
  ])('is all debt, with red equity, when %s is worth less than the debt', (value, debt, equity) => {
    show(owing(value, debt))

    expect(widths()).toEqual(['100%', '0%'])
    expect(part('asset-ownership')).toHaveTextContent(/100%Debt/)
    expect(within(part('asset-ownership')).getByText(equity)).toHaveClass('text-danger')
  })

  it('has no bar without a valuation', () => {
    show({ ...specAsset, latestValuation: null })

    expect(within(part('asset-ownership')).queryByRole('img')).not.toBeInTheDocument()
  })
})

describe('AssetCard chart heading row', () => {
  it('shows the heading and the total as at the latest month', () => {
    show()

    expect(screen.getByRole('heading', { level: 3, name: 'Cash Invested Over Time' })).toBeInTheDocument()
    expect(part('asset-chart-total')).toHaveTextContent(/Total As At Nov 2026:\s*\$136,356/)
    expect(screen.getByRole('img', { name: 'Nov 2026: cash invested +$136,356.00' })).toBeInTheDocument()
  })

  it('omits the total without months', () => {
    show(assetNetPositionOf([]))

    expect(part('asset-chart-total')).toHaveTextContent('Cash Invested Over Time')
    expect(part('asset-chart-total')).not.toHaveTextContent('Total As At')
    expect(screen.getByText("No transactions match this asset's income or expense accounts yet.")).toBeInTheDocument()
  })
})

describe('AssetCard information icons', () => {
  it.each([
    ['Total Cash Invested', "Expenses less income on this asset's accounts, to date."],
    ['Better Off By', 'The valuation less the debt less the total cash invested.'],
    ['Ownership Structure', 'Debt and equity as shares of the latest valuation.'],
    ['Cash Invested Over Time', 'The running total of cash invested, by month.'],
  ])('explains %s', (heading, text) => {
    show()

    expect(screen.getByRole('button', { name: `About ${heading}` })).toHaveAccessibleDescription(text)
  })

  it('names the icon after the worse-off heading', () => {
    show(worse)

    expect(screen.getByRole('button', { name: 'About Worse Off By' })).toBeInTheDocument()
  })

  it('opens on keyboard focus and closes on Escape', async () => {
    const user = userEvent.setup()
    show()

    await user.tab()

    const popup = () => document.querySelector('[data-slot="tooltip-popup"]')
    expect(screen.getByRole('button', { name: 'About Total Cash Invested' })).toHaveFocus()
    await expect.poll(popup).toBeInTheDocument()
    await user.keyboard('{Escape}')
    await expect.poll(popup).toBeNull()
  })
})

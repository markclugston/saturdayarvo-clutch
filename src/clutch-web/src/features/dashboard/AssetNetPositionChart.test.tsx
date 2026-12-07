import { fireEvent, render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { describe, expect, it } from 'vitest'
import { AssetNetPositionChart } from './AssetNetPositionChart'
import { assetNetPositionOf } from './testSupport'

const months = () => screen.getAllByRole('img', { name: /\d{4}: outlay/ })
const marker = (month: HTMLElement) => month.querySelector('[data-part="point"]')!
const pointY = (month: HTMLElement) => Number(marker(month).getAttribute('cy'))
const zeroY = () => Number(document.querySelector('[data-part="zero"]')!.getAttribute('y1'))
const panel = () => screen.queryByRole('tooltip')

const TWO = assetNetPositionOf([
  ['-500.00', '0.00', '500.00'],
  ['700.00', '2000.00', '800.00'],
])

describe('AssetNetPositionChart', () => {
  it('plots each month at its outlay, newest on the left, in the primary colour', () => {
    render(<AssetNetPositionChart asset={TWO} />)

    expect(months().map((month) => month.getAttribute('aria-label')))
      .toEqual(['Feb 2026: outlay +$700.00', 'Jan 2026: outlay −$500.00'])
    const [newest, older] = months() as [HTMLElement, HTMLElement]
    expect(pointY(newest)).toBeLessThan(zeroY())
    expect(pointY(older)).toBeGreaterThan(zeroY())
    expect(marker(newest)).toHaveClass('fill-primary')
    expect(screen.getByText('Feb 2026')).toBeInTheDocument()
    expect(screen.queryByText('$700.00')).not.toBeInTheDocument()
  })

  it('always draws the zero line, even when every outlay is above it', () => {
    render(<AssetNetPositionChart asset={assetNetPositionOf([['100.00', '100.00', '0.00']])} />)

    expect(document.querySelector('[data-part="zero"]')).toBeInTheDocument()
    expect(pointY(months()[0]!)).toBeLessThan(zeroY())
  })

  it('shows one month as a single point that can be focused', async () => {
    render(<AssetNetPositionChart asset={assetNetPositionOf([['100.00', '100.00', '0.00']])} />)

    const [only] = months() as [HTMLElement]
    expect(only.querySelectorAll('[data-part="line"]')).toHaveLength(0)
    await userEvent.tab()
    expect(only).toHaveFocus()
    expect(panel()).toBeInTheDocument()
  })

  it('says so when no transaction matches', () => {
    render(<AssetNetPositionChart asset={assetNetPositionOf([])} />)

    expect(screen.getByText("No transactions match this asset's income or expense accounts yet.")).toBeInTheDocument()
    expect(screen.queryByRole('img')).not.toBeInTheDocument()
  })

  it('keeps older months in a scrolling row beyond the 12 in view', () => {
    render(<AssetNetPositionChart asset={assetNetPositionOf(
      Array.from({ length: 12 }, () => ['1.00', '1.00', '0.00'] as [string, string, string]),
    )} />)

    expect(months()).toHaveLength(12)
    expect(document.querySelector('[data-part="scroller"]')).toHaveClass('overflow-x-auto')
  })
})

describe('AssetNetPositionChart hover panel', () => {
  it('opens on hover with the month, outlay, income and expense, and closes on leave', async () => {
    const { container } = render(<AssetNetPositionChart asset={TWO} />)
    const [newest] = months() as [HTMLElement]

    await userEvent.hover(newest)

    const tooltip = panel()!
    expect(tooltip).toHaveTextContent(/Feb 2026\s*Outlay\+\$700\.00Income\+\$2,000\.00Expense\+\$800\.00/)
    expect(newest).toHaveAttribute('aria-describedby', tooltip.id)
    fireEvent.pointerLeave(container.firstElementChild!)
    expect(panel()).not.toBeInTheDocument()
  })

  it('opens on keyboard focus and closes on Escape and blur', async () => {
    render(<AssetNetPositionChart asset={TWO} />)

    await userEvent.tab()
    expect(panel()).toHaveTextContent('Feb 2026')
    await userEvent.keyboard('{Escape}')
    expect(panel()).not.toBeInTheDocument()
    await userEvent.tab()
    expect(panel()).toHaveTextContent('Jan 2026')
    await userEvent.tab()
    expect(panel()).not.toBeInTheDocument()
  })

  it('shows zero values as a zero amount', async () => {
    render(<AssetNetPositionChart asset={TWO} />)

    await userEvent.hover(months()[1]!)

    expect(panel()).toHaveTextContent(/Income\$0\.00Expense\+\$500\.00/)
  })
})

import { fireEvent, render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { describe, expect, it } from 'vitest'
import { AssetNetPositionChart } from './AssetNetPositionChart'
import { assetNetPositionOf } from './testSupport'

const months = () => screen.getAllByRole('img', { name: /\d{4}: cash invested/ })
const marker = (month: HTMLElement) => month.querySelector('[data-part="point"]')!
const pointY = (month: HTMLElement) => Number(marker(month).getAttribute('cy'))
const zeroY = () => Number(document.querySelector('[data-part="zero"]')!.getAttribute('y1'))
const panel = () => screen.queryByRole('tooltip')

const TWO = assetNetPositionOf([
  ['-500.00', '0.00', '500.00'],
  ['700.00', '2000.00', '800.00'],
])

describe('AssetNetPositionChart', () => {
  // One shape for all months: a slice per month left hairline seams between the columns.
  it('shades the area between the line and zero as one shape', () => {
    render(<AssetNetPositionChart asset={TWO} />)

    const areas = document.querySelectorAll('[data-part="area"]')
    expect(areas).toHaveLength(1)
    const [newest, older] = months() as [HTMLElement, HTMLElement]
    expect(areas[0]!.getAttribute('points'))
      .toBe(`0.5,${zeroY()} 0.5,${pointY(newest)} 1.5,${pointY(older)} 1.5,${zeroY()}`)
    expect(areas[0]!.closest('svg')).toHaveAttribute('viewBox', expect.stringMatching(/^0 0 2 /))
    expect(areas[0]!.getAttribute('fill')).toBe(`url(#${document.querySelector('linearGradient')!.id})`)
  })

  it('fades the shading to transparent at zero', () => {
    render(<AssetNetPositionChart asset={TWO} />)

    const gradient = document.querySelector('linearGradient')!
    const top = Number(gradient.getAttribute('y1'))
    const bottom = Number(gradient.getAttribute('y2'))
    const clear = gradient.querySelector('stop[stop-opacity="0"]')!
    expect(top + Number(clear.getAttribute('offset')) * (bottom - top)).toBeCloseTo(zeroY())
  })

  it('plots each month at its position, newest on the left, in the primary colour', () => {
    render(<AssetNetPositionChart asset={TWO} />)

    expect(months().map((month) => month.getAttribute('aria-label')))
      .toEqual(['Feb 2026: cash invested −$700.00', 'Jan 2026: cash invested +$500.00'])
    expect(document.body.innerHTML).not.toMatch(/outlay/i)
    const [newest, older] = months() as [HTMLElement, HTMLElement]
    expect(pointY(newest)).toBeLessThan(zeroY())
    expect(pointY(older)).toBeGreaterThan(zeroY())
    expect(marker(newest)).toHaveClass('fill-primary')
    expect(screen.getByText('Feb 2026')).toBeInTheDocument()
    expect(screen.queryByText('$700.00')).not.toBeInTheDocument()
  })

  it('always draws the zero line, even when every position is above it', () => {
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
    expect(only).toHaveClass('rounded-control', 'focus-visible:focus-ring')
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
  it('opens on hover with the month, cash invested, income and expense, and closes on leave', async () => {
    const { container } = render(<AssetNetPositionChart asset={TWO} />)
    const [newest] = months() as [HTMLElement]

    await userEvent.hover(newest)

    const tooltip = panel()!
    expect(tooltip).toHaveTextContent(/Feb 2026\s*Cash Invested−\$700\.00Income\+\$2,000\.00Expense\+\$800\.00/)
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

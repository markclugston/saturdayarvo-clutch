import { fireEvent, render, screen, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { describe, expect, it } from 'vitest'
import { NetPositionTrendChart } from './NetPositionTrendChart'
import { sampleSheet, trendOf } from './testSupport'

const points = () => Array.from(document.querySelectorAll('[data-part="point"]'))
const lines = () => Array.from(document.querySelectorAll('[data-part="line"]'))
const zeroY = () => Number(document.querySelector('[data-part="zero"]')!.getAttribute('y1'))
const cy = (point: Element) => Number(point.getAttribute('cy'))

describe('NetPositionTrendChart', () => {
  it('shows the Net Position Trend title and the 13 months on the axis, newest on the left', () => {
    render(<NetPositionTrendChart currencyCode="AUD" trend={sampleSheet.trend} />)

    expect(screen.getByRole('heading', { level: 2, name: 'Net Position Trend' })).toBeInTheDocument()
    const labels = Array.from(document.querySelectorAll('[data-part="month-label"]')).map((each) => each.textContent)
    expect(labels).toHaveLength(13)
    expect(labels[0]).toBe('Nov 2026')
    expect(labels[12]).toBe('Nov 2025')
  })

  it('shows every month it is given, not only the last 13', () => {
    render(<NetPositionTrendChart currencyCode="AUD" trend={trendOf(Array.from({ length: 30 }, () => '100.00'))} />)

    const labels = Array.from(document.querySelectorAll('[data-part="month-label"]')).map((each) => each.textContent)
    expect(labels).toHaveLength(30)
    expect(labels[0]).toBe('Nov 2026')
    expect(labels[29]).toBe('Jun 2024')
    expect(points()).toHaveLength(30)
  })

  it('plots a point per month with data, joined by a line, with $0 on the axis', () => {
    render(<NetPositionTrendChart currencyCode="AUD" trend={sampleSheet.trend} />)

    expect(points()).toHaveLength(13)
    expect(lines()).toHaveLength(12)
    expect(zeroY()).toBeGreaterThan(cy(points()[0]!))
    // Rising values are plotted higher up the plot, and the newest month is first.
    expect(cy(points()[0]!)).toBeLessThan(cy(points()[12]!))
    expect(document.querySelector('[data-part="amount-axis"]')).toHaveTextContent('$0')
  })

  it('draws no point for a month before the first data and no line into it', () => {
    const trend = trendOf([null, null, null, '100.00', '200.00', ...Array.from({ length: 8 }, () => '300.00')])
    render(<NetPositionTrendChart currencyCode="AUD" trend={trend} />)

    expect(points()).toHaveLength(10)
    expect(lines()).toHaveLength(9)
    expect(document.querySelectorAll('[data-part="month-label"]')).toHaveLength(13)
  })

  it('breaks the line at a month with no data between two with data', () => {
    const trend = trendOf(['100.00', '120.00', null, '150.00', ...Array.from({ length: 9 }, () => '150.00')])
    render(<NetPositionTrendChart currencyCode="AUD" trend={trend} />)

    expect(points()).toHaveLength(12)
    expect(lines()).toHaveLength(10)
  })

  it('plots a negative Net Position below the zero line', () => {
    const trend = trendOf(['-500.00', ...Array.from({ length: 12 }, () => '100.00')])
    render(<NetPositionTrendChart currencyCode="AUD" trend={trend} />)

    expect(cy(points()[12]!)).toBeGreaterThan(zeroY())
    expect(cy(points()[11]!)).toBeLessThan(zeroY())
  })

  it('names the period and the latest Net Position, with every month available as a table', () => {
    render(<NetPositionTrendChart currencyCode="AUD" trend={sampleSheet.trend} />)

    expect(screen.getByRole('img', { name: 'Net Position from Nov 2025 to Nov 2026, latest $2,480,000.00' }))
      .toBeInTheDocument()
    const table = screen.getByRole('table', { name: 'Net Position by month' })
    const rows = within(table).getAllByRole('row').slice(1)
    expect(rows).toHaveLength(13)
    expect(within(table).getAllByRole('columnheader').map((cell) => cell.textContent))
      .toEqual(['Month', 'Total Assets', 'Total Liabilities', 'Net Position'])
    expect(within(rows[0]!).getAllByRole('cell').map((cell) => cell.textContent))
      .toEqual(['Nov 2026', '$2,728,000.00', '$248,000.00', '$2,480,000.00'])
  })

  it('says there is no data for a month without one', () => {
    render(<NetPositionTrendChart currencyCode="AUD" trend={trendOf([null, ...Array.from({ length: 12 }, () => '1.00')])} />)

    const rows = within(screen.getByRole('table')).getAllByRole('row').slice(1)
    expect(within(rows.at(-1)!).getAllByRole('cell').map((cell) => cell.textContent)).toEqual(['Nov 2025', 'No data', 'No data', 'No data'])
  })

  it('names the period with no latest amount when no month has data', () => {
    render(<NetPositionTrendChart currencyCode="AUD" trend={trendOf(Array.from({ length: 13 }, () => null))} />)

    expect(screen.getByRole('img', { name: 'Net Position from Nov 2025 to Nov 2026, no data yet' })).toBeInTheDocument()
    expect(points()).toHaveLength(0)
  })
})

describe('NetPositionTrendChart hover panel', () => {
  const months = () => Array.from(document.querySelectorAll<HTMLElement>('[data-part="month"]'))
  const frame = (container: HTMLElement) => container.querySelector('[data-part="amount-axis"]')!.parentElement!

  it('opens on hover with the month and Total Assets, Total Liabilities and Net Position in order', async () => {
    render(<NetPositionTrendChart currencyCode="AUD" trend={sampleSheet.trend} />)

    expect(screen.queryByRole('tooltip')).not.toBeInTheDocument()
    await userEvent.hover(months()[0]!)

    const panel = screen.getByRole('tooltip')
    expect(within(panel).getByText('Nov 2026')).toBeInTheDocument()
    expect(within(panel).getAllByRole('term').map((term) => term.textContent))
      .toEqual(['Total Assets', 'Total Liabilities', 'Net Position'])
    expect(within(panel).getAllByRole('definition').map((value) => value.textContent))
      .toEqual(['$2,728,000.00', '$248,000.00', '$2,480,000.00'])
    expect(months()[0]).toHaveAttribute('aria-describedby', panel.id)
  })

  it('shows an earlier month its own figures', async () => {
    render(<NetPositionTrendChart currencyCode="AUD" trend={sampleSheet.trend} />)

    await userEvent.hover(months()[12]!)

    const panel = screen.getByRole('tooltip')
    expect(within(panel).getByText('Nov 2025')).toBeInTheDocument()
    expect(within(panel).getAllByRole('definition').map((value) => value.textContent))
      .toEqual(['$1,936,000.00', '$176,000.00', '$1,760,000.00'])
  })

  it('shows a negative Net Position with its sign', async () => {
    render(<NetPositionTrendChart currencyCode="AUD" trend={trendOf(['-500.00', ...Array.from({ length: 12 }, () => '100.00')])} />)

    await userEvent.hover(months()[12]!)

    expect(within(screen.getByRole('tooltip')).getAllByRole('definition').at(-1)).toHaveTextContent('-$500.00')
  })

  it('opens on keyboard focus and closes on Escape and blur', async () => {
    render(<NetPositionTrendChart currencyCode="AUD" trend={sampleSheet.trend} />)

    await userEvent.tab()
    expect(months()[0]).toHaveFocus()
    expect(screen.getByRole('tooltip')).toHaveTextContent('Nov 2026')
    await userEvent.keyboard('{Escape}')
    expect(screen.queryByRole('tooltip')).not.toBeInTheDocument()
    await userEvent.tab()
    expect(screen.getByRole('tooltip')).toHaveTextContent('Oct 2026')
    await userEvent.tab({ shift: true })
    await userEvent.tab({ shift: true })
    expect(screen.queryByRole('tooltip')).not.toBeInTheDocument()
  })

  it('closes when the pointer leaves the chart', async () => {
    const { container } = render(<NetPositionTrendChart currencyCode="AUD" trend={sampleSheet.trend} />)

    await userEvent.hover(months()[0]!)
    fireEvent.pointerLeave(frame(container))

    expect(screen.queryByRole('tooltip')).not.toBeInTheDocument()
  })

  it('gives a month with data an accessible name and a focus ring, and a month with none no stop or panel', async () => {
    render(<NetPositionTrendChart currencyCode="AUD" trend={trendOf([null, null, ...Array.from({ length: 11 }, () => '100.00')])} />)

    const all = months()
    expect(all).toHaveLength(13)
    expect(all[0]).toHaveAttribute('aria-label', 'Nov 2026: Net Position $100.00')
    expect(all[0]).toHaveClass('rounded-control', 'focus-visible:focus-ring')
    expect(all[0]).toHaveAttribute('tabindex', '0')
    for (const empty of all.slice(11)) {
      expect(empty).not.toHaveAttribute('tabindex')
      expect(empty).toHaveAttribute('aria-hidden', 'true')
      await userEvent.hover(empty)
      expect(screen.queryByRole('tooltip')).not.toBeInTheDocument()
    }
  })

  it('keeps the scrolling region keyboard reachable only when no month is', () => {
    const { unmount } = render(<NetPositionTrendChart currencyCode="AUD" trend={sampleSheet.trend} />)
    expect(screen.getByRole('region', { name: 'Net Position Trend Chart' })).not.toHaveAttribute('tabindex')
    unmount()

    render(<NetPositionTrendChart currencyCode="AUD" trend={trendOf(Array.from({ length: 13 }, () => null))} />)
    expect(screen.getByRole('region', { name: 'Net Position Trend Chart' })).toHaveAttribute('tabindex', '0')
  })

  it('keeps the point, line and month label counts', () => {
    render(<NetPositionTrendChart currencyCode="AUD" trend={sampleSheet.trend} />)

    expect(points()).toHaveLength(13)
    expect(lines()).toHaveLength(12)
    expect(document.querySelectorAll('[data-part="month-label"]')).toHaveLength(13)
  })
})

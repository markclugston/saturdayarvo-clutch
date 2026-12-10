import { render, screen, within } from '@testing-library/react'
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
    expect(within(rows[0]!).getAllByRole('cell').map((cell) => cell.textContent)).toEqual(['Nov 2026', '$2,480,000.00'])
  })

  it('says there is no data for a month without one', () => {
    render(<NetPositionTrendChart currencyCode="AUD" trend={trendOf([null, ...Array.from({ length: 12 }, () => '1.00')])} />)

    const rows = within(screen.getByRole('table')).getAllByRole('row').slice(1)
    expect(within(rows.at(-1)!).getAllByRole('cell').map((cell) => cell.textContent)).toEqual(['Nov 2025', 'No data'])
  })

  it('names the period with no latest amount when no month has data', () => {
    render(<NetPositionTrendChart currencyCode="AUD" trend={trendOf(Array.from({ length: 13 }, () => null))} />)

    expect(screen.getByRole('img', { name: 'Net Position from Nov 2025 to Nov 2026, no data yet' })).toBeInTheDocument()
    expect(points()).toHaveLength(0)
  })
})

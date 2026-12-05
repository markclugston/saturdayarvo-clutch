import { render, screen, within } from '@testing-library/react'
import { describe, expect, it } from 'vitest'
import { NetPositionCard } from './NetPositionCard'
import { netPositions } from './testSupport'

const box = (testId: string) => within(screen.getByTestId(testId))

describe('NetPositionCard', () => {
  it('shows the title and the last day of the month under it, with no month in the boxes', () => {
    render(<NetPositionCard position={netPositions.rise} title="Net Position" />)

    const heading = screen.getByRole('heading', { level: 2, name: 'Net Position' })
    expect(heading.nextElementSibling).toHaveTextContent(/^As of 30 Nov 2026$/)
    expect(heading.nextElementSibling).toHaveClass('text-fg-secondary')
    expect(screen.queryByText(/A summary of your financial position/)).not.toBeInTheDocument()
    expect(screen.queryByText('Nov 2026')).not.toBeInTheDocument()
    expect(screen.queryByText(/As at/)).not.toBeInTheDocument()
  })

  it('uses the Assets menu icon for Total Assets', () => {
    render(<NetPositionCard position={netPositions.rise} title="Net Position" />)

    expect(screen.getByTestId('net-total-assets').querySelector('svg')).toHaveClass('lucide-gem')
  })

  it('lays the boxes out as the Cash at Bank boxes are: left aligned, content width', () => {
    render(<NetPositionCard position={netPositions.rise} title="Net Position" />)

    const box = screen.getByTestId('net-total-assets')
    expect(box.parentElement).toHaveClass('flex', 'flex-wrap', 'gap-3')
    expect(box.parentElement!.className).not.toMatch(/grid|justify-|grow/)
    expect(box).toHaveClass('flex-wrap', 'min-w-0')
    expect(box.innerHTML + box.className).not.toMatch(/\b(w-full|grow|flex-1|basis-|justify-between)/)
  })

  it('shows the three totals in order', () => {
    render(<NetPositionCard position={netPositions.rise} title="Net Position" />)

    const boxes = Array.from(screen.getByTestId('net-total-assets').parentElement!.children) as HTMLElement[]
    expect(boxes.map((each) => each.dataset.testid))
      .toEqual(['net-total-assets', 'net-total-liabilities', 'net-position'])
    for (const [index, label, amount] of [
      [0, 'Total Assets', '$842,317.56'],
      [1, 'Total Liabilities', '$613,102.18'],
      [2, 'Net Position', '$229,215.38'],
    ] as const) {
      expect(boxes[index]!.querySelector('dt')).toHaveTextContent(label)
      expect(within(boxes[index]!).getByText(amount)).toBeInTheDocument()
    }
  })

  it('shows a negative net position with a minus sign', () => {
    render(<NetPositionCard position={netPositions.negativePrior} title="Net Position" />)

    expect(box('net-position').getByText('-$50.00')).toBeInTheDocument()
  })

  it('has no controls in its boxes', () => {
    render(<NetPositionCard position={netPositions.rise} title="Net Position" />)

    expect(screen.queryByRole('button')).not.toBeInTheDocument()
  })

  it('says there is no month-end data', () => {
    render(<NetPositionCard position={undefined} title="Net Position" />)

    expect(screen.getByRole('heading', { level: 2, name: 'Net Position' })).toBeInTheDocument()
    expect(screen.getByText('There is no month-end data yet.')).toBeInTheDocument()
    expect(screen.queryByText(/As at|As of/)).not.toBeInTheDocument()
    expect(screen.queryByTestId('net-total-assets')).not.toBeInTheDocument()
  })
})

/** The badge, percentage and "vs" line of a box, or null when the box has none. */
const change = (testId: string) => box(testId).queryByTestId('month-change')

const BOXES = ['net-total-assets', 'net-total-liabilities', 'net-position'] as const

describe('NetPositionCard movement', () => {
  it('shows each rise with its sign and percentage, green except for liabilities', () => {
    render(<NetPositionCard position={netPositions.rise} title="Net Position" />)

    expect(change('net-total-assets')).toHaveTextContent('Increase +$48,221.39+6.1% vs Oct 2026')
    expect(change('net-total-liabilities')).toHaveTextContent('Increase +$12,438.77+2.1% vs Oct 2026')
    expect(change('net-position')).toHaveTextContent('Increase +$35,782.62+18.5% vs Oct 2026')
    for (const [testId, tone] of [
      ['net-total-assets', 'bg-success-bg'],
      ['net-total-liabilities', 'bg-danger-bg'],
      ['net-position', 'bg-success-bg'],
    ] as const) {
      expect(change(testId)!.firstElementChild).toHaveClass(tone)
      expect(change(testId)!.querySelector('.lucide-arrow-up')).toBeInTheDocument()
    }
  })

  it('shows each fall with its sign and percentage, red except for liabilities', () => {
    render(<NetPositionCard position={netPositions.fall} title="Net Position" />)

    expect(change('net-total-assets')).toHaveTextContent('Decrease −$48,221.39−5.7% vs Oct 2026')
    expect(change('net-total-liabilities')).toHaveTextContent('Decrease −$12,438.77−2.0% vs Oct 2026')
    expect(change('net-position')).toHaveTextContent('Decrease −$35,782.62−15.6% vs Oct 2026')
    for (const [testId, tone] of [
      ['net-total-assets', 'bg-danger-bg'],
      ['net-total-liabilities', 'bg-success-bg'],
      ['net-position', 'bg-danger-bg'],
    ] as const) {
      expect(change(testId)!.firstElementChild).toHaveClass(tone)
      expect(change(testId)!.querySelector('.lucide-arrow-down')).toBeInTheDocument()
    }
  })

  it('shows no change in amber on every box', () => {
    render(<NetPositionCard position={netPositions.flat} title="Net Position" />)

    for (const testId of BOXES) {
      expect(change(testId)).toHaveTextContent('No change $0.000.0% vs Oct 2026')
      expect(change(testId)!.firstElementChild).toHaveClass('bg-warning-bg')
      expect(change(testId)!.querySelector('.lucide-minus')).toBeInTheDocument()
    }
  })

  it('shows no badge, percentage or "vs" line without a prior month', () => {
    render(<NetPositionCard position={netPositions.noPrior} title="Net Position" />)

    for (const testId of BOXES) {
      expect(change(testId)).not.toBeInTheDocument()
    }
    expect(screen.queryByText(/vs |%/)).not.toBeInTheDocument()
  })

  it('shows the change without a percentage when the previous amount is zero', () => {
    render(<NetPositionCard position={netPositions.zeroPrior} title="Net Position" />)

    expect(change('net-total-assets')).toHaveTextContent('Increase +$842,317.56vs Oct 2026')
    expect(screen.queryByText(/%/)).not.toBeInTheDocument()
  })

  it('signs the percentage by the change when the previous net position is negative', () => {
    render(<NetPositionCard position={netPositions.negativePrior} title="Net Position" />)

    expect(change('net-position')).toHaveTextContent('Increase +$150.00+75.0% vs Oct 2026')
  })
})

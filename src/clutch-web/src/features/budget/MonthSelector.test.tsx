import { render, screen, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { describe, expect, it, vi } from 'vitest'
import { MonthSelector } from './MonthSelector'
import { addMonths, lastCompleteMonth, monthLabel, monthOf } from './months'

// The arrows by position, left then right, so a swapped pair cannot pass on names alone.
function arrows() {
  const [left, right] = within(screen.getByRole('group', { name: 'Month' })).getAllByRole('button')
  return { left: left!, right: right! }
}

describe('MonthSelector', () => {
  it('steps back in time with the right arrow and forward with the left arrow', async () => {
    const onChange = vi.fn()
    render(<MonthSelector latest="2026-12" month="2026-11" onChange={onChange} />)

    expect(screen.getByText('November 2026')).toBeInTheDocument()
    expect(arrows().left).toHaveAccessibleName('Next Month')
    expect(arrows().right).toHaveAccessibleName('Previous Month')
    await userEvent.click(arrows().right)
    await userEvent.click(arrows().left)

    expect(onChange).toHaveBeenNthCalledWith(1, '2026-10')
    expect(onChange).toHaveBeenNthCalledWith(2, '2026-12')
  })

  it('crosses the year', async () => {
    const onChange = vi.fn()
    render(<MonthSelector latest="2026-12" month="2026-01" onChange={onChange} />)

    await userEvent.click(arrows().right)

    expect(onChange).toHaveBeenCalledWith('2025-12')
  })

  it('stops the right arrow at the first month and the left arrow at the last complete month', () => {
    const { rerender } = render(<MonthSelector latest="2026-12" month="0001-01" onChange={vi.fn()} />)
    expect(arrows().right).toBeDisabled()
    expect(arrows().left).toBeEnabled()
    rerender(<MonthSelector latest="2026-12" month="2026-12" onChange={vi.fn()} />)
    expect(arrows().left).toBeDisabled()
    expect(arrows().right).toBeEnabled()
  })
})

describe('months', () => {
  it('reads the local month, names it and adds to it', () => {
    expect(monthOf(new Date(2026, 10, 30, 23, 59))).toBe('2026-11')
    expect(monthLabel('2026-02')).toBe('February 2026')
    expect(addMonths('2026-11', 14)).toBe('2028-01')
    expect(lastCompleteMonth(new Date(2026, 11, 12))).toBe('2026-11')
    expect(lastCompleteMonth(new Date(2027, 0, 1))).toBe('2026-12')
    expect(addMonths('2026-01', -13)).toBe('2024-12')
  })
})

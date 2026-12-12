import { render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { describe, expect, it, vi } from 'vitest'
import { MonthSelector } from './MonthSelector'
import { addMonths, lastCompleteMonth, monthLabel, monthOf } from './months'

describe('MonthSelector', () => {
  it('shows the month by name and steps to the previous and next month', async () => {
    const onChange = vi.fn()
    render(<MonthSelector latest="2026-12" month="2026-11" onChange={onChange} />)

    expect(screen.getByText('November 2026')).toBeInTheDocument()
    await userEvent.click(screen.getByRole('button', { name: 'Previous Month' }))
    await userEvent.click(screen.getByRole('button', { name: 'Next Month' }))

    expect(onChange).toHaveBeenNthCalledWith(1, '2026-10')
    expect(onChange).toHaveBeenNthCalledWith(2, '2026-12')
  })

  it('crosses the year', async () => {
    const onChange = vi.fn()
    render(<MonthSelector latest="2026-12" month="2026-01" onChange={onChange} />)

    await userEvent.click(screen.getByRole('button', { name: 'Previous Month' }))

    expect(onChange).toHaveBeenCalledWith('2025-12')
  })

  it('stops at the first month the server accepts and at the last complete month', () => {
    const { rerender } = render(<MonthSelector latest="2026-12" month="0001-01" onChange={vi.fn()} />)
    expect(screen.getByRole('button', { name: 'Previous Month' })).toBeDisabled()
    rerender(<MonthSelector latest="2026-12" month="2026-12" onChange={vi.fn()} />)
    expect(screen.getByRole('button', { name: 'Next Month' })).toBeDisabled()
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

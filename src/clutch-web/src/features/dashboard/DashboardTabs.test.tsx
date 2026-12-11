import { render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { describe, expect, it, vi } from 'vitest'
import { DEFAULT_DASHBOARD_TAB, DashboardTabs } from './DashboardTabs'

describe('DashboardTabs', () => {
  it('is a Dashboard navigation listing the tabs in order', () => {
    render(<DashboardTabs onSelect={() => {}} selected="cash-at-bank" />)

    const nav = screen.getByRole('navigation', { name: 'Dashboard' })
    expect(Array.from(nav.querySelectorAll('button')).map((button) => button.textContent))
      .toEqual(['Balance Sheet', 'Cash at Bank', 'Properties', 'Mortgages'])
  })

  it('defaults to the Balance Sheet tab', () => {
    expect(DEFAULT_DASHBOARD_TAB).toBe('balance-sheet')
  })

  it('marks only the selected tab as current', () => {
    render(<DashboardTabs onSelect={() => {}} selected="balance-sheet" />)

    expect(screen.getByRole('button', { name: 'Balance Sheet' })).toHaveAttribute('aria-current', 'true')
    expect(screen.getByRole('button', { name: 'Cash at Bank' })).not.toHaveAttribute('aria-current')
    expect(screen.getByRole('button', { name: 'Properties' })).not.toHaveAttribute('aria-current')
    expect(screen.getByRole('button', { name: 'Mortgages' })).not.toHaveAttribute('aria-current')
  })

  it('marks Properties as current when it is selected, with a decorative icon', () => {
    render(<DashboardTabs onSelect={() => {}} selected="properties" />)

    const tab = screen.getByRole('button', { name: 'Properties' })
    expect(tab).toHaveAttribute('aria-current', 'true')
    expect(tab.querySelector('svg')).toHaveAttribute('aria-hidden', 'true')
  })

  it('selects another tab by click and by keyboard', async () => {
    const onSelect = vi.fn()
    render(<DashboardTabs onSelect={onSelect} selected="balance-sheet" />)

    await userEvent.click(screen.getByRole('button', { name: 'Cash at Bank' }))
    await userEvent.tab()
    await userEvent.keyboard('{Enter}')

    expect(onSelect).toHaveBeenNthCalledWith(1, 'cash-at-bank')
    expect(onSelect).toHaveBeenNthCalledWith(2, 'properties')
  })

  it('reaches every tab with the Tab key', async () => {
    render(<DashboardTabs onSelect={() => {}} selected="balance-sheet" />)

    await userEvent.tab()
    expect(screen.getByRole('button', { name: 'Balance Sheet' })).toHaveFocus()
    await userEvent.tab()
    expect(screen.getByRole('button', { name: 'Cash at Bank' })).toHaveFocus()
    await userEvent.tab()
    expect(screen.getByRole('button', { name: 'Properties' })).toHaveFocus()
    await userEvent.tab()
    expect(screen.getByRole('button', { name: 'Mortgages' })).toHaveFocus()
  })

  it('does not select the current tab', async () => {
    const onSelect = vi.fn()
    render(<DashboardTabs onSelect={onSelect} selected="cash-at-bank" />)

    await userEvent.click(screen.getByRole('button', { name: 'Cash at Bank' }))

    expect(onSelect).not.toHaveBeenCalled()
  })
})

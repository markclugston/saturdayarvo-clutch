import { screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { useState } from 'react'
import { describe, expect, it, vi } from 'vitest'
import { PageErrorBoundary } from '@/components/error-boundary/PageErrorBoundary'
import { renderWithQueryClient } from '@/test/renderWithQueryClient'
import { DashboardPage } from './DashboardPage'
import { DEFAULT_DASHBOARD_TAB, type DashboardTab } from './DashboardTabs'

const crash = { current: false }

vi.mock('./CashAtBankTab', () => ({ CashAtBankTab: () => <p>Cash at Bank content</p> }))
const propertiesState = { fail: false }

vi.mock('./PropertiesTab', () => ({
  PropertiesTab: () => {
    if (propertiesState.fail) throw new Error('properties boom')
    return <p>Properties content</p>
  },
}))
vi.mock('@/features/balance-sheet/BalanceSheetPage', () => ({
  BalanceSheetPage: () => {
    if (crash.current) throw new Error('boom')
    return <section aria-label="Balance Sheet"><p>Balance Sheet content</p></section>
  },
}))
vi.mock('@/features/mortgages/MortgagesPage', () => ({
  MortgagesPage: ({ userId }: { userId: string }) => <p>Mortgages content for {userId}</p>,
}))

function Harness({ initial = DEFAULT_DASHBOARD_TAB }: { initial?: DashboardTab }) {
  const [tab, setTab] = useState<DashboardTab>(initial)
  return (
    <PageErrorBoundary>
      <DashboardPage
        onOpenAccount={() => {}}
        onOpenAsset={() => {}}
        onSelectTab={setTab}
        tab={tab}
        userId="user-1"
      />
    </PageErrorBoundary>
  )
}

describe('DashboardPage', () => {
  it('leads the Dashboard region with the tab strip and no page heading', () => {
    renderWithQueryClient(<Harness />)

    const region = screen.getByRole('region', { name: 'Dashboard' })
    expect(screen.queryByRole('heading', { level: 1 })).not.toBeInTheDocument()
    expect(region.firstElementChild).toBe(screen.getByRole('navigation', { name: 'Dashboard' }))
  })

  it('does not move focus onto a tab on opening, so no focus ring shows until the keyboard is used', () => {
    renderWithQueryClient(<Harness />)

    expect(screen.getByRole('navigation', { name: 'Dashboard' })).not.toContainElement(document.activeElement as HTMLElement)
  })

  it('opens on Balance Sheet', () => {
    renderWithQueryClient(<Harness />)

    expect(screen.getByRole('button', { name: 'Balance Sheet' })).toHaveAttribute('aria-current', 'true')
    expect(screen.getByText('Balance Sheet content')).toBeInTheDocument()
    expect(screen.queryByText('Cash at Bank content')).not.toBeInTheDocument()
  })

  it('shows each tab\'s page under the same strip', async () => {
    renderWithQueryClient(<Harness />)

    await userEvent.click(screen.getByRole('button', { name: 'Balance Sheet' }))
    expect(screen.getByText('Balance Sheet content')).toBeInTheDocument()
    expect(screen.queryByText('Cash at Bank content')).not.toBeInTheDocument()

    await userEvent.click(screen.getByRole('button', { name: 'Properties' }))
    expect(screen.getByText('Properties content')).toBeInTheDocument()
    expect(screen.queryByText('Balance Sheet content')).not.toBeInTheDocument()
    expect(screen.queryByRole('heading', { level: 1 })).not.toBeInTheDocument()

    await userEvent.click(screen.getByRole('button', { name: 'Mortgages' }))
    expect(screen.getByText('Mortgages content for user-1')).toBeInTheDocument()
    expect(screen.queryByRole('heading', { level: 1 })).not.toBeInTheDocument()
  })

  it('reaches Properties in one selection from any tab', async () => {
    renderWithQueryClient(<Harness />)

    for (const from of ['Cash at Bank', 'Balance Sheet', 'Mortgages']) {
      await userEvent.click(screen.getByRole('button', { name: from }))
      await userEvent.click(screen.getByRole('button', { name: 'Properties' }))
      expect(screen.getByText('Properties content')).toBeInTheDocument()
    }
  })

  it('leaves the other tab showing when the Properties tab fails, and the reverse', async () => {
    propertiesState.fail = true
    vi.spyOn(console, 'error').mockImplementation(() => {})
    try {
      renderWithQueryClient(<Harness initial="properties" />)
      expect(screen.getByText(/could not be displayed/)).toBeInTheDocument()

      await userEvent.click(screen.getByRole('button', { name: 'Cash at Bank' }))
      expect(screen.getByText('Cash at Bank content')).toBeInTheDocument()
      expect(screen.queryByText(/could not be displayed/)).not.toBeInTheDocument()

      propertiesState.fail = false
      await userEvent.click(screen.getByRole('button', { name: 'Properties' }))
      expect(screen.getByText('Properties content')).toBeInTheDocument()
    } finally {
      propertiesState.fail = false
      vi.restoreAllMocks()
    }
  })

  it('keeps a tab\'s error in that tab and clears it on change', async () => {
    crash.current = true
    vi.spyOn(console, 'error').mockImplementation(() => {})
    try {
      renderWithQueryClient(<Harness initial="balance-sheet" />)

      expect(screen.getByText(/could not be displayed/)).toBeInTheDocument()
      expect(screen.getByRole('navigation', { name: 'Dashboard' })).toBeInTheDocument()

      await userEvent.click(screen.getByRole('button', { name: 'Cash at Bank' }))
      expect(screen.getByText('Cash at Bank content')).toBeInTheDocument()
      expect(screen.queryByText(/could not be displayed/)).not.toBeInTheDocument()
    } finally {
      crash.current = false
      vi.restoreAllMocks()
    }
  })
})


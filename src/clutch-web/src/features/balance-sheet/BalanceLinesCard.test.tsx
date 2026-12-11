import { render, screen, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { describe, expect, it, vi } from 'vitest'
import type { BalanceSheetLine } from '@/lib/api/schemas'
import { BalanceLinesCard } from './BalanceLinesCard'

const PROPERTY = '00000000-0000-4000-8000-000000000011'
const ASSETS: BalanceSheetLine[] = [
  { kind: 'asset', id: PROPERTY, name: 'Property', amount: '2574842.80' },
  { kind: 'asset', id: '00000000-0000-4000-8000-000000000012', name: 'Superannuation', amount: '654280.55' },
  { kind: 'savings', id: null, name: 'Savings', amount: '126877.84' },
  { kind: 'asset', id: '00000000-0000-4000-8000-000000000013', name: 'Collectables', amount: '100.00' },
]

function renderAssets(lines = ASSETS, total = '3356101.19', onOpen: (id: string) => void = vi.fn()) {
  return render(
    <BalanceLinesCard
      currencyCode="AUD"
      emptyMessage="Add an account or an asset to see it here."
      lines={lines}
      onOpen={onOpen}
      testId="balance-assets"
      title="Assets"
      total={total}
    />,
  )
}

const rows = () => within(screen.getByRole('table')).getAllByRole('row').slice(1)

describe('BalanceLinesCard', () => {
  it('shows the title with its Total beside it', () => {
    renderAssets()

    const card = screen.getByTestId('balance-assets')
    expect(within(card).getByRole('heading', { level: 2, name: 'Assets' })).toBeInTheDocument()
    expect(card).toHaveTextContent('Total')
    expect(card).toHaveTextContent('$3,356,101.19')
  })

  it('lists the lines in the order given with amount, share and the type icon', () => {
    renderAssets()

    expect(rows().map((row) => within(row).getAllByRole('cell')[1]?.textContent))
      .toEqual(['Property', 'Superannuation', 'Savings', 'Collectables'])
    const property = rows()[0]!
    expect(within(property).getByText('$2,574,842.80')).toBeInTheDocument()
    expect(within(property).getByText('77%')).toBeInTheDocument()
    expect(property.querySelector('svg')).toHaveClass('lucide-trending-up')
    expect(rows()[2]!.querySelector('svg')).toHaveClass('lucide-piggy-bank')
  })

  it('uses the credit card icon for a liability account and shows an amount under 1% as "<1%"', () => {
    render(
      <BalanceLinesCard
        currencyCode="AUD"
        emptyMessage="There are no liabilities at this month end."
        lines={[
          { kind: 'account', id: '00000000-0000-4000-8000-000000000021', name: 'Home Loan Offset', amount: '872416.32' },
          { kind: 'account', id: '00000000-0000-4000-8000-000000000022', name: 'Card', amount: '1.00' },
        ]}
        onOpen={vi.fn()}
        testId="balance-liabilities"
        title="Liabilities"
        total="872417.32"
      />,
    )

    expect(rows()[0]!.querySelector('svg')).toHaveClass('lucide-credit-card')
    expect(within(rows()[1]!).getByText('<1%')).toBeInTheDocument()
  })

  it('names the table and its columns for screen readers, with no visible header row', () => {
    renderAssets()

    const table = screen.getByRole('table', { name: 'Assets' })
    const headers = within(table).getAllByRole('columnheader', { hidden: true })
    expect(headers.map((header) => header.textContent)).toEqual(['Type', 'Name', 'Amount', 'Share', 'Share Bar'])
    // Every header's text is screen-reader-only, and the header cells have no padding, so no row shows.
    expect(Array.from(table.querySelectorAll('thead th')).every((header) => header.firstElementChild?.matches('.sr-only')
      && header.classList.contains('p-0'))).toBe(true)
    expect(screen.getByRole('region', { name: 'Assets' })).toBeInTheDocument()
  })

  it('gives each bar an accessible name stating its share of the total', () => {
    renderAssets()

    expect(screen.getByRole('img', { name: 'Property 77% of Total Assets' })).toBeInTheDocument()
    expect(screen.getByRole('img', { name: 'Collectables <1% of Total Assets' })).toBeInTheDocument()
  })

  it('fills each bar to its share', () => {
    renderAssets([{ kind: 'asset', id: PROPERTY, name: 'Property', amount: '50.00' }], '200.00')

    const fill = screen.getByRole('img', { name: 'Property 25% of Total Assets' }).firstElementChild
    expect(fill).toHaveStyle({ width: '25%' })
  })

  it('shows a long name in full on one line, neither cut off nor wrapped', () => {
    const name = 'A very long asset name '.repeat(8).trim()
    renderAssets([{ kind: 'asset', id: PROPERTY, name, amount: '10.00' }], '10.00')

    const cell = screen.getByText(name)
    expect(cell).toHaveClass('whitespace-nowrap', 'font-medium')
    expect(cell).not.toHaveClass('truncate')
  })

  it('shows the 5 largest lines and an Other adding up the rest', () => {
    const many = Array.from({ length: 8 }, (_, index) => ({
      kind: 'asset' as const,
      id: `00000000-0000-4000-8000-${String(index + 1).padStart(12, '0')}`,
      name: `Holding ${index + 1}`,
      amount: `${800 - index * 100}.00`,
    }))
    renderAssets(many, '3600.00')

    const names = screen.getAllByRole('row').slice(1).map((row) => row.querySelectorAll('td')[1]!.textContent)
    expect(names).toEqual(['Holding 1', 'Holding 2', 'Holding 3', 'Holding 4', 'Holding 5', 'Other'])
    expect(screen.getByRole('row', { name: /Other/ })).toHaveTextContent('$600.00')
  })

  it('opens a line with an id from a click anywhere on its row', async () => {
    const onOpen = vi.fn()
    renderAssets(ASSETS, '3356101.19', onOpen)
    const row = rows()[0]!

    expect(row).toHaveClass('cursor-pointer')
    // Tinted like a navigation tab: every cell on hover, rounded at the row's ends.
    const cells = within(row).getAllByRole('cell')
    expect(cells.every((cell) => cell.classList.contains('group-hover:bg-hover'))).toBe(true)
    expect(cells[0]).toHaveClass('rounded-l-control')
    expect(cells.at(-1)).toHaveClass('rounded-r-control')
    await userEvent.click(within(row).getByText('$2,574,842.80'))
    await userEvent.click(within(row).getByRole('button', { name: 'Property' }))

    expect(onOpen.mock.calls).toEqual([[PROPERTY], [PROPERTY]])
  })

  it('opens once from Enter and from Space on the name button', async () => {
    const onOpen = vi.fn()
    renderAssets(ASSETS, '3356101.19', onOpen)

    screen.getByRole('button', { name: 'Property' }).focus()
    await userEvent.keyboard('{Enter}')
    expect(onOpen).toHaveBeenCalledTimes(1)
    await userEvent.keyboard(' ')
    expect(onOpen).toHaveBeenCalledTimes(2)
    expect(onOpen).toHaveBeenLastCalledWith(PROPERTY)
  })

  it('gives Savings and Other no button, pointer or hover tint, and opens nothing from them', async () => {
    const onOpen = vi.fn()
    const many = Array.from({ length: 8 }, (_, index) => ({
      kind: 'asset' as const,
      id: `00000000-0000-4000-8000-${String(index + 1).padStart(12, '0')}`,
      name: `Holding ${index + 1}`,
      amount: `${800 - index * 100}.00`,
    }))
    const { unmount } = renderAssets(ASSETS, '3356101.19', onOpen)
    const savings = rows()[2]!
    expect(screen.queryByRole('button', { name: 'Savings' })).not.toBeInTheDocument()
    expect(savings).not.toHaveClass('cursor-pointer')
    expect(savings.innerHTML).not.toContain('group-hover')
    await userEvent.click(savings)
    unmount()

    renderAssets(many, '3600.00', onOpen)
    const other = screen.getByRole('row', { name: /Other/ })
    expect(within(other).queryByRole('button')).not.toBeInTheDocument()
    expect(other).not.toHaveClass('cursor-pointer')
    await userEvent.click(other)

    expect(onOpen).not.toHaveBeenCalled()
  })

  it('keeps the card, its title and a $0.00 Total, and shows the empty message instead of rows', () => {
    renderAssets([], '0.00')

    expect(screen.getByRole('heading', { level: 2, name: 'Assets' })).toBeInTheDocument()
    expect(screen.getByTestId('balance-assets')).toHaveTextContent('$0.00')
    expect(screen.getByText('Add an account or an asset to see it here.')).toHaveClass('text-fg-secondary')
    expect(screen.queryByRole('table')).not.toBeInTheDocument()
  })
})

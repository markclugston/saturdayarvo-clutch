import { QueryClientProvider } from '@tanstack/react-query'
import { screen, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { useState } from 'react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { ThemeProvider } from '@/components/theme/ThemeProvider'
import { ToastProvider } from '@/components/ui/toast'
import { apiRequest } from '@/lib/api/client'
import type { BudgetTransaction } from '@/lib/api/schemas'
import { renderWithQueryClient } from '@/test/renderWithQueryClient'
import { BudgetTransactionsCard } from './BudgetTransactionsCard'
import { sampleSummary, sampleTransactions, transaction } from './testSupport'

vi.mock('@/lib/api/client', async (importActual) => ({
  ...await importActual<typeof import('@/lib/api/client')>(),
  apiRequest: vi.fn(),
}))

const ownTransactions = [
  transaction('g1', 'MILK', '3.00', 'groceries'),
  transaction('g2', 'BREAD', '4.00', 'groceries'),
]

function Harness({ items }: { items: BudgetTransaction[] }) {
  const [selected, setSelected] = useState<string[]>([])
  return (
    <ToastProvider>
      <BudgetTransactionsCard
        items={items}
        month="2026-11"
        onSelectedChange={setSelected}
        selected={selected}
        summary={sampleSummary}
      />
    </ToastProvider>
  )
}

describe('BudgetTransactionsCard', () => {
  beforeEach(() => {
    vi.resetAllMocks()
  })

  it('lists date, description with its account, allocation path and amount, with the category as a pill', () => {
    renderWithQueryClient(<Harness items={sampleTransactions} />)

    const table = screen.getByRole('table', { name: 'Transactions' })
    expect(within(table).getAllByRole('columnheader').map((header) => header.textContent)).toEqual([
      '', 'Date', 'Description', 'Category', 'Confidence', 'Amount', 'Actions',
    ])
    const first = within(table).getAllByRole('row')[1]!
    expect(first).toHaveTextContent('14 Nov 2026')
    expect(first).toHaveTextContent('WOOLWORTHS 1234')
    expect(first).toHaveTextContent('Everyday')
    expect(first).toHaveTextContent('Groceries')
    expect(within(first).getByRole('button', { name: 'Category For WOOLWORTHS 1234: Food > Groceries' })).toHaveAttribute('title', 'Food > Groceries')
    expect(first).toHaveTextContent('$56.40')
    expect(screen.getByTitle('WOOLWORTHS 1234')).toBeInTheDocument()
    expect(screen.getByRole('button', { name: /^Category For SERVO 4412/ })).toBeInTheDocument()
  })

  const allocated = [
    transaction('a1', 'EXACT', '1.00', 'groceries', '2026-11-14', 'Automatic', 100),
    transaction('a2', 'MODEL', '2.00', 'groceries', '2026-11-13', 'Automatic', 93),
    transaction('a3', 'MINE', '3.00', 'groceries', '2026-11-12', 'Manual'),
    transaction('a4', 'LOOSE', '4.00', null, '2026-11-11'),
  ]
  const confidenceCells = () => within(screen.getByRole('table', { name: 'Transactions' }))
    .getAllByRole('row').slice(1, 5).map((row) => within(row).getAllByRole('cell')[4]!)

  it('shows each kind of allocation in the Confidence column, never as the word Manual', async () => {
    renderWithQueryClient(<Harness items={allocated} />)

    const cells = confidenceCells()
    expect(cells.map((cell) => cell.textContent)).toEqual(['100%', '93%', 'You allocated this transaction yourself.', ''])
    const mark = within(cells[2]!).getByRole('img', { name: 'Allocated by you' })
    expect(within(cells[3]!).queryByRole('img')).not.toBeInTheDocument()
    expect(screen.queryByText('Manual')).not.toBeInTheDocument()

    await userEvent.tab()
    mark.focus()
    expect((await screen.findAllByText('You allocated this transaction yourself.')).length).toBeGreaterThan(0)
  })

  it('right aligns the Confidence column with its header, as list numbers are', () => {
    renderWithQueryClient(<Harness items={allocated} />)

    expect(screen.getByRole('columnheader', { name: 'Confidence' })).toHaveClass('text-right')
    confidenceCells().forEach((cell) => expect(cell).toHaveClass('text-right', 'tabular-nums'))
  })

  it('updates the confidence when the list is read again', () => {
    const view = renderWithQueryClient(<Harness items={[allocated[1]!]} />)
    expect(screen.getByText('93%')).toBeInTheDocument()

    view.rerender(
      <ThemeProvider>
        <QueryClientProvider client={view.queryClient}>
          <Harness items={[{ ...allocated[1]!, confidencePercent: 81 }]} />
        </QueryClientProvider>
      </ThemeProvider>,
    )

    expect(screen.getByText('81%')).toBeInTheDocument()
    expect(screen.queryByText('93%')).not.toBeInTheDocument()
  })

  it('reads an unallocated transaction as Unallocated', () => {
    renderWithQueryClient(<Harness items={[transaction('t9', 'LOOSE', '1.00', null)]} />)

    expect(screen.getByText('Unallocated')).toBeInTheDocument()
  })

  it('says what to do when there is nothing to review', () => {
    renderWithQueryClient(<Harness items={[]} />)

    expect(screen.queryByRole('table')).not.toBeInTheDocument()
    expect(screen.getByText('Choose another month or category to review its transactions.')).toBeInTheDocument()
    expect(screen.getByText('0 transactions in November 2026')).toBeInTheDocument()
  })

  it('offers the category button for the selection only once something is selected, and selects all', async () => {
    renderWithQueryClient(<Harness items={ownTransactions} />)
    const bulk = { name: /Selected Transactions|^Category For .*: Food > Groceries$/ }
    expect(screen.queryByTestId('budget-bulk-bar')).not.toBeInTheDocument()

    await userEvent.click(screen.getByRole('checkbox', { name: 'Select MILK' }))
    expect(screen.getByText('1 Selected')).toBeInTheDocument()
    expect(screen.getByRole('checkbox', { name: 'Select All Transactions' })).toHaveAttribute('aria-checked', 'mixed')
    await userEvent.click(screen.getByRole('checkbox', { name: 'Select All Transactions' }))

    expect(screen.getByText('2 Selected')).toBeInTheDocument()
    const button = within(screen.getByTestId('budget-bulk-bar')).getByRole('button', bulk)
    expect(button).toHaveAccessibleName('Category For 2 Selected Transactions: Food > Groceries')
    expect(button).toHaveTextContent('Groceries')
    await userEvent.click(screen.getByRole('checkbox', { name: 'Select All Transactions' }))
    expect(screen.queryByText(/Selected/)).not.toBeInTheDocument()
  })

  it('opens the picker with the current category marked, and moves every selected transaction', async () => {
    vi.mocked(apiRequest).mockResolvedValue({ changed: 2, unchanged: 0 } as never)
    renderWithQueryClient(<Harness items={ownTransactions} />)
    await userEvent.click(screen.getByRole('checkbox', { name: 'Select All Transactions' }))

    await userEvent.click(screen.getByRole('button', { name: /^Category For 2 Selected Transactions/ }))

    expect(await screen.findByRole('option', { name: 'Groceries' })).toHaveAttribute('aria-selected', 'true')
    await userEvent.click(screen.getByRole('option', { name: 'Home' }))
    expect(apiRequest).toHaveBeenCalledWith(
      '/api/budget-review/allocations',
      expect.anything(),
      { method: 'PUT', body: JSON.stringify({ transactionIds: ['g1', 'g2'], categoryId: 'home' }) },
    )
    expect(await screen.findByText('Moved 2 transactions to Home')).toBeInTheDocument()
  })

  const noted: BudgetTransaction = {
    ...transaction('n1', 'BUNNINGS ALTONA', '9.00', null),
    noteCoverages: ['Description', 'Merchant'],
    notes: [
      { id: 'd', coverage: 'Description', text: 'Near the station', version: 1 },
      { id: 'm', coverage: 'Merchant', text: 'Hardware', version: 1 },
    ],
  }

  it('shows each note under the account, in italics, as its text alone', () => {
    renderWithQueryClient(<Harness items={[noted]} />)

    const cell = within(screen.getByRole('table', { name: 'Transactions' })).getAllByRole('cell')[2]!
    const lines = within(cell).getAllByRole('button')
    expect(lines.map((line) => line.getAttribute('aria-label'))).toEqual([
      'Edit Note: Near the station',
      'Edit Note: Hardware',
    ])
    expect(lines.map((line) => line.textContent)).toEqual([
      'Near the station', 'Hardware',
    ])
    lines.forEach((line) => {
      expect(line).toHaveClass('italic', 'text-fg-secondary')
      expect(line.firstElementChild).toHaveClass('truncate')
    })
    expect(cell.textContent).toBe('BUNNINGS ALTONAEverydayNear the stationHardware')
  })

  const rowButtons = () => within(within(screen.getByRole('table', { name: 'Transactions' }))
    .getAllByRole('cell').at(-1)!).queryAllByRole('button').map((button) => button.getAttribute('aria-label'))

  it.each([
    ['Add Note on a row with none', { ...noted, notes: [] }, ['Add Note to BUNNINGS ALTONA']],
    ['Edit Note on a row with one', { ...noted, notes: [noted.notes[0]!] }, ['Edit Note for BUNNINGS ALTONA']],
    ['Edit Note on a row with both', noted, ['Edit Note for BUNNINGS ALTONA']],
    ['nothing where no coverage is offered', { ...noted, notes: [], noteCoverages: [] }, []],
  ] as const)('offers %s', (_what, item, names) => {
    renderWithQueryClient(<Harness items={[item as BudgetTransaction]} />)

    expect(rowButtons()).toEqual(names)
  })

  it('opens the existing note from the row button and from its line', async () => {
    renderWithQueryClient(<Harness items={[{ ...noted, notes: [noted.notes[1]!] }]} />)

    await userEvent.click(screen.getByRole('button', { name: 'Edit Note for BUNNINGS ALTONA' }))
    expect(screen.getByRole('textbox', { name: 'Note' })).toHaveValue('Hardware')
    await userEvent.click(screen.getByRole('button', { name: 'Cancel' }))
    await userEvent.click(screen.getByRole('button', { name: 'Edit Note: Hardware' }))

    expect(screen.getByRole('dialog', { name: 'Edit Note' })).toBeInTheDocument()
    expect(screen.getByRole('textbox', { name: 'Note' })).toHaveValue('Hardware')
  })

  it('says how many transactions are listed for the month', () => {
    renderWithQueryClient(<Harness items={ownTransactions} />)

    expect(screen.getByText('2 transactions in November 2026')).toBeInTheDocument()
  })

  it('disables the category button with the rule\'s message over 500 selected', async () => {
    const many = Array.from({ length: 501 }, (_, index) => transaction(`m${index}`, `ITEM ${index}`, '1.00', null))
    renderWithQueryClient(<Harness items={many} />)

    await userEvent.click(screen.getByRole('checkbox', { name: 'Select All Transactions' }))

    expect(screen.getByText('501 Selected')).toBeInTheDocument()
    expect(screen.getByRole('button', { name: /^Category For 501 Selected Transactions/ })).toBeDisabled()
    expect(screen.getByText('Select 500 or fewer transactions.')).toBeInTheDocument()
    expect(apiRequest).not.toHaveBeenCalled()
  }, 30000)
})

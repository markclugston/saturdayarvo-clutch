import { screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { ApiError, apiRequest } from '@/lib/api/client'
import type { BudgetTransaction, TransactionNote } from '@/lib/api/schemas'
import { renderWithQueryClient } from '@/test/renderWithQueryClient'
import { transaction } from './testSupport'
import { TransactionNoteDialog } from './TransactionNoteDialog'

vi.mock('@/lib/api/client', async (importActual) => ({
  ...await importActual<typeof import('@/lib/api/client')>(),
  apiRequest: vi.fn(),
}))

const both: BudgetTransaction = {
  ...transaction('t1', 'BUNNINGS ALTONA', '3.00', null),
  noteCoverages: ['Description', 'Merchant'],
}
const note: TransactionNote = { id: 'n1', coverage: 'Merchant', text: 'Hardware', version: 3 }

const onClose = vi.fn()

function open(item: BudgetTransaction = both, editing?: TransactionNote) {
  return renderWithQueryClient(
    <TransactionNoteDialog item={item} month="2026-11" note={editing} onClose={onClose} />,
  )
}

const field = () => screen.getByRole('textbox', { name: 'Note' })
const save = () => userEvent.click(screen.getByRole('button', { name: 'Save' }))
const sent = () => vi.mocked(apiRequest).mock.calls.map(([path, , init]) => [path, init?.method, init?.body])

describe('TransactionNoteDialog', () => {
  beforeEach(() => {
    vi.resetAllMocks()
    vi.mocked(apiRequest).mockResolvedValue(note as never)
  })

  it('adds a note, This Description chosen first', async () => {
    open()
    expect(screen.getByRole('dialog', { name: 'Add Note' })).toBeInTheDocument()
    expect(screen.getByRole('radio', { name: 'This Description' })).toBeChecked()
    expect(field()).toHaveValue('')

    await userEvent.type(field(), '  Hardware  ')
    await save()

    await waitFor(() => expect(onClose).toHaveBeenCalled())
    expect(sent()).toEqual([[
      '/api/budget-review/notes', 'POST',
      JSON.stringify({ transactionId: 't1', coverage: 'Description', text: 'Hardware' }),
    ]])
  })

  it('adds a note covering the merchant', async () => {
    open()

    await userEvent.click(screen.getByRole('radio', { name: 'This Merchant' }))
    await userEvent.type(field(), 'Tools')
    await save()

    expect(sent()[0]![2]).toBe(JSON.stringify({ transactionId: 't1', coverage: 'Merchant', text: 'Tools' }))
  })

  it.each([
    ['This Description', { ...both, noteCoverages: ['Description'] } as BudgetTransaction],
    ['This Transaction', { ...both, noteCoverages: ['Transaction'] } as BudgetTransaction],
  ])('shows %s as fixed text when it is the only choice', (label, item) => {
    open(item)

    expect(screen.queryByRole('radiogroup')).not.toBeInTheDocument()
    expect(screen.getByText(label)).toBeInTheDocument()
  })

  it('opens on the row\'s existing note, its text filled in', () => {
    open({ ...both, notes: [note] })

    expect(screen.getByRole('dialog', { name: 'Edit Note' })).toBeInTheDocument()
    expect(screen.getByRole('radio', { name: 'This Merchant' })).toBeChecked()
    expect(field()).toHaveValue('Hardware')
  })

  it('shows the whole of a long note in a multi-line field', () => {
    const long = 'A long explanation. '.repeat(25).trim()
    open(both, { ...note, text: long })

    expect(field().tagName).toBe('TEXTAREA')
    expect(field()).toHaveValue(long)
  })

  it('shows each coverage\'s own note when chosen, keeping what was typed', async () => {
    open({ ...both, notes: [note] })
    await userEvent.type(field(), ' and tools')

    await userEvent.click(screen.getByRole('radio', { name: 'This Description' }))
    expect(screen.getByRole('dialog', { name: 'Add Note' })).toBeInTheDocument()
    expect(field()).toHaveValue('')
    await userEvent.type(field(), 'Near the station')
    await userEvent.click(screen.getByRole('radio', { name: 'This Merchant' }))
    expect(field()).toHaveValue('Hardware and tools')
    await userEvent.click(screen.getByRole('radio', { name: 'This Description' }))
    await save()

    expect(sent()).toEqual([[
      '/api/budget-review/notes', 'POST',
      JSON.stringify({ transactionId: 't1', coverage: 'Description', text: 'Near the station' }),
    ]])
  })

  it('edits the text only, never moving a note to another coverage', async () => {
    open({ ...both, notes: [note] }, note)
    expect(screen.getByRole('dialog', { name: 'Edit Note' })).toBeInTheDocument()
    expect(field()).toHaveValue('Hardware')

    await userEvent.clear(field())
    await userEvent.type(field(), 'Tools')
    await save()

    await waitFor(() => expect(onClose).toHaveBeenCalled())
    expect(sent()).toEqual([['/api/budget-review/notes/n1', 'PUT', JSON.stringify({ text: 'Tools', version: 3 })]])
  })

  it('removes a cleared note at once, with no confirmation', async () => {
    vi.mocked(apiRequest).mockResolvedValue(undefined as never)
    open(both, note)

    await userEvent.clear(field())
    await userEvent.type(field(), '   ')
    await save()

    await waitFor(() => expect(onClose).toHaveBeenCalled())
    expect(sent()).toEqual([['/api/budget-review/notes/n1', 'PUT', JSON.stringify({ text: '', version: 3 })]])
    expect(screen.queryByRole('alertdialog')).not.toBeInTheDocument()
  })

  it('counts the characters and refuses over 500 without a request', async () => {
    open()
    expect(screen.getByText('0 / 500')).toBeInTheDocument()

    await userEvent.click(field())
    await userEvent.paste('a'.repeat(501))
    expect(screen.getByText('501 / 500')).toBeInTheDocument()
    await save()

    expect(screen.getByText('Enter a note of up to 500 characters.')).toBeInTheDocument()
    expect(field()).toHaveAttribute('aria-invalid', 'true')
    expect(field()).toHaveFocus()
    expect(apiRequest).not.toHaveBeenCalled()
  })

  it('asks for text when adding a blank note', async () => {
    open()

    await save()

    expect(screen.getByText('Enter a note.')).toBeInTheDocument()
    expect(apiRequest).not.toHaveBeenCalled()
  })

  it('shows each field the server refused at that field', async () => {
    vi.mocked(apiRequest).mockRejectedValue(new ApiError(400, {
      status: 400,
      errors: {
        text: ['Server says text.'],
        coverage: ['Server says coverage.'],
        transactionId: ['Server says transaction.'],
      },
    }))
    open()

    await userEvent.type(field(), 'a')
    await save()

    expect(await screen.findByText('Server says text.')).toBeInTheDocument()
    expect(screen.getByText('Server says coverage.')).toBeInTheDocument()
    expect(screen.getByText('Server says transaction.')).toBeInTheDocument()
    expect(onClose).not.toHaveBeenCalled()
  })

  it('shows a refused version', async () => {
    vi.mocked(apiRequest).mockRejectedValue(new ApiError(400, { status: 400, errors: { version: ['Server says version.'] } }))
    open(both, note)

    await save()

    expect(await screen.findByText('Server says version.')).toBeInTheDocument()
  })

  it('stays open on a conflict, keeping the typed text', async () => {
    vi.mocked(apiRequest).mockRejectedValue(new ApiError(409, { status: 409 }))
    open(both, note)

    await userEvent.type(field(), ' and tools')
    await save()

    expect(await screen.findByRole('alert'))
      .toHaveTextContent('This note was changed elsewhere; reload to see the latest')
    expect(field()).toHaveValue('Hardware and tools')
    expect(onClose).not.toHaveBeenCalled()
  })

  it('says so when the save fails for another reason', async () => {
    vi.mocked(apiRequest).mockRejectedValue(new ApiError(500, { status: 500 }))
    open()

    await userEvent.type(field(), 'a')
    await save()

    expect(await screen.findByRole('alert')).toHaveTextContent('Unable to save the note. Please try again.')
  })

  it('shows progress at once and cannot be saved twice or closed while saving', async () => {
    vi.mocked(apiRequest).mockReturnValue(new Promise(() => {}) as never)
    open()

    await userEvent.type(field(), 'a')
    await save()

    expect(screen.getByRole('button', { name: 'Saving…' })).toBeDisabled()
    expect(screen.getByRole('button', { name: 'Cancel' })).toBeDisabled()
    await userEvent.keyboard('{Escape}')
    expect(onClose).not.toHaveBeenCalled()
  })

  it('closes on Cancel without a request', async () => {
    open()

    await userEvent.click(screen.getByRole('button', { name: 'Cancel' }))

    expect(onClose).toHaveBeenCalled()
    expect(apiRequest).not.toHaveBeenCalled()
  })
})

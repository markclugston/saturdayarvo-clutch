import { screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { ApiError } from '@/lib/api/client'
import type { ImportLimits } from '@/lib/api/schemas'
import { renderWithQueryClient } from '@/test/renderWithQueryClient'
import { getImportLimits, updateImportLimits } from './api'
import { ImportLimitsPage } from './ImportLimitsPage'

vi.mock('./api', () => ({
  getImportLimits: vi.fn(),
  updateImportLimits: vi.fn(),
}))

const defaultLimits = {
  maxFileSizeBytes: 10 * 1024 * 1024,
  maxRowsPerImport: 10_000,
  maxImportAttemptsPerUserPerMinute: 5,
}

const labels = [
  'Maximum File Size (Bytes)',
  'Maximum Rows per Import',
  'Maximum Attempts per User per Minute',
] as const

const REQUIRED = 'Enter a whole number of 1 or more'
const TOO_LARGE = 'Enter a whole number no larger than 2,147,483,647'
const DETAIL = 'Provide positive values for all import limits.'

function rejection(errors?: Record<string, string[]>) {
  return new ApiError(400, { title: 'The import limits are invalid.', detail: DETAIL, errors })
}

async function renderPage() {
  const user = userEvent.setup()
  renderWithQueryClient(<ImportLimitsPage onBack={vi.fn()} />)
  await screen.findByLabelText(labels[0])
  return user
}

const field = (label: string) => screen.getByLabelText(label)
const save = () => screen.getByRole('button', { name: 'Save Limits' })

async function replace(user: ReturnType<typeof userEvent.setup>, label: string, text: string) {
  await user.clear(field(label))
  await user.type(field(label), text)
}

describe('ImportLimitsPage', () => {
  let stored: ImportLimits

  beforeEach(() => {
    vi.resetAllMocks()
    stored = defaultLimits
    vi.mocked(getImportLimits).mockImplementation(async () => stored)
    vi.mocked(updateImportLimits).mockImplementation(async (limits) => {
      stored = limits
      return limits
    })
  })

  describe('formatting', () => {
    it('shows each saved limit grouped, right aligned, with a numeric keypad', async () => {
      await renderPage()

      expect(field(labels[0])).toHaveValue('10,485,760')
      expect(field(labels[1])).toHaveValue('10,000')
      expect(field(labels[2])).toHaveValue('5')
      for (const label of labels) {
        expect(field(label)).toHaveClass('text-right', 'tabular-nums')
        expect(field(label)).toHaveAttribute('inputmode', 'numeric')
      }
      expect(save()).toBeDisabled()
    })

    it.each(labels)('%s shows plain digits while edited and groups them on leaving', async (label) => {
      const user = await renderPage()

      await replace(user, label, '20000')
      expect(field(label)).toHaveValue('20000')
      await user.tab()
      expect(field(label)).toHaveValue('20,000')
      await user.click(field(label))
      expect(field(label)).toHaveValue('20000')
    })

    it('focusing a field shows its digits without enabling Save', async () => {
      const user = await renderPage()

      await user.click(field(labels[0]))

      expect(field(labels[0])).toHaveValue('10485760')
      expect(save()).toBeDisabled()
    })

    it.each(labels)('%s never displays typed or pasted non-digits', async (label) => {
      const user = await renderPage()

      await replace(user, label, '-a $1,2e+3')
      expect(field(label)).toHaveValue('123')

      await user.clear(field(label))
      await user.paste('$12,500')
      expect(field(label)).toHaveValue('12500')

      await user.clear(field(label))
      await user.paste('12.50')
      expect(field(label)).toHaveValue('12')

      await replace(user, label, '007')
      await user.tab()
      expect(field(label)).toHaveValue('7')
    })
  })

  describe('saving', () => {
    it('saves the entered numbers and shows them grouped', async () => {
      const user = await renderPage()

      await replace(user, labels[0], '2000000')
      await replace(user, labels[1], '20000')
      await replace(user, labels[2], '1200')
      await user.click(save())

      await waitFor(() => expect(save()).toBeDisabled())
      expect(updateImportLimits).toHaveBeenCalledOnce()
      expect(vi.mocked(updateImportLimits).mock.calls[0]?.[0]).toEqual({
        maxFileSizeBytes: 2_000_000,
        maxRowsPerImport: 20_000,
        maxImportAttemptsPerUserPerMinute: 1_200,
      })
      expect(field(labels[0])).toHaveValue('2,000,000')
      expect(field(labels[1])).toHaveValue('20,000')
      expect(field(labels[2])).toHaveValue('1,200')
    })

    it('accepts the largest storable value', async () => {
      const user = await renderPage()

      await replace(user, labels[0], '2147483647')
      await user.click(save())

      await waitFor(() => expect(updateImportLimits).toHaveBeenCalledOnce())
      expect(vi.mocked(updateImportLimits).mock.calls[0]?.[0]).toEqual({
        ...defaultLimits,
        maxFileSizeBytes: 2_147_483_647,
      })
    })
  })

  describe('validation', () => {
    const invalid = labels.flatMap((label) => [
      [label, '', '0', REQUIRED],
      [label, '0', '0', REQUIRED],
      [label, '2147483648', '2,147,483,648', TOO_LARGE],
      [label, '99999999999999999999', '99,999,999,999,999,999,999', TOO_LARGE],
    ])

    it.each(invalid)('%s of "%s" shows an error on the field and saves nothing', async (label, entry, idle, message) => {
      const user = await renderPage()

      await user.clear(field(label))
      if (entry) {
        await user.type(field(label), entry)
      }
      await user.tab()
      expect(field(label)).toHaveValue(idle)
      await user.click(save())

      expect(field(label)).toBeInvalid()
      expect(field(label)).toHaveAccessibleDescription(message)
      expect(field(label)).toHaveFocus()
      for (const other of labels.filter((candidate) => candidate !== label)) {
        expect(field(other)).toBeValid()
      }
      expect(updateImportLimits).not.toHaveBeenCalled()
    })

    it('reports every failing field, focuses the first, and clears an error when its field changes', async () => {
      const user = await renderPage()

      await user.clear(field(labels[1]))
      await user.clear(field(labels[2]))
      await user.click(save())

      expect(field(labels[1])).toHaveAccessibleDescription(REQUIRED)
      expect(field(labels[2])).toHaveAccessibleDescription(REQUIRED)
      expect(field(labels[1])).toHaveFocus()

      await user.type(field(labels[1]), '10')
      expect(field(labels[1])).toBeValid()
      expect(field(labels[2])).toBeInvalid()

      await user.click(save())
      expect(updateImportLimits).not.toHaveBeenCalled()

      await user.type(field(labels[2]), '3')
      await user.click(save())

      await waitFor(() => expect(updateImportLimits).toHaveBeenCalledOnce())
    })
  })

  describe('server errors', () => {
    it.each([
      ['MaxFileSizeBytes', labels[0]],
      ['MaxRowsPerImport', labels[1]],
      ['MaxImportAttemptsPerUserPerMinute', labels[2]],
      ['maxRowsPerImport', labels[1]],
    ])('shows the %s error on its field and keeps the entered values', async (key, label) => {
      vi.mocked(updateImportLimits).mockRejectedValue(rejection({ [key]: ['Value must be positive.', 'Second.'] }))
      const user = await renderPage()

      await replace(user, label, '4321')
      await user.click(save())

      await waitFor(() => expect(field(label)).toBeInvalid())
      expect(field(label)).toHaveAccessibleDescription('Value must be positive.')
      expect(field(label)).toHaveFocus()
      expect(field(label)).toHaveValue('4321')
      expect(screen.queryByRole('alert')).not.toBeInTheDocument()
      await user.tab()
      expect(field(label)).toHaveValue('4,321')
      expect(save()).toBeEnabled()
    })

    it.each([
      ['no field errors', undefined],
      ['only an unknown key', { Other: ['Something else.'] }],
    ])('shows a rejection with %s for the whole form', async (_name, errors) => {
      vi.mocked(updateImportLimits).mockRejectedValue(rejection(errors))
      const user = await renderPage()

      await replace(user, labels[1], '20')
      await user.click(save())

      expect(await screen.findByRole('alert')).toHaveTextContent(DETAIL)
      for (const label of labels) {
        expect(field(label)).toBeValid()
      }
      expect(field(labels[1])).toHaveValue('20')
    })

    it('shows both when only some keys match a field', async () => {
      vi.mocked(updateImportLimits).mockRejectedValue(
        rejection({ MaxRowsPerImport: ['Value must be positive.'], Other: ['Something else.'] }),
      )
      const user = await renderPage()

      await replace(user, labels[1], '20')
      await user.click(save())

      expect(await screen.findByRole('alert')).toHaveTextContent(DETAIL)
      expect(field(labels[1])).toHaveAccessibleDescription('Value must be positive.')
    })

    it('drops an earlier server rejection when the next save is stopped on screen', async () => {
      vi.mocked(updateImportLimits).mockRejectedValue(rejection())
      const user = await renderPage()
      await replace(user, labels[1], '20')
      await user.click(save())
      await screen.findByRole('alert')

      await user.clear(field(labels[1]))
      await user.click(save())

      expect(field(labels[1])).toHaveAccessibleDescription(REQUIRED)
      await waitFor(() => expect(screen.queryByRole('alert')).not.toBeInTheDocument())
      expect(updateImportLimits).toHaveBeenCalledOnce()
    })
  })

  it('returns to the application with its named button', async () => {
    const user = userEvent.setup()
    const onBack = vi.fn()
    renderWithQueryClient(<ImportLimitsPage onBack={onBack} />)

    await screen.findByRole('heading', { name: 'Import Limits' })
    const backButton = screen.getByRole('button', { name: 'Back to the Application' })
    expect(backButton).toHaveFocus()
    expect(backButton.tagName).toBe('BUTTON')
    await user.click(backButton)

    expect(onBack).toHaveBeenCalledOnce()
  })
})

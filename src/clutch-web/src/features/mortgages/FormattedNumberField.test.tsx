import { act, render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { useState } from 'react'
import { describe, expect, it } from 'vitest'
import { clean, formatCurrency, formatPercent, formatWholeNumber, FormattedNumberField } from './FormattedNumberField'

function Field({ decimals }: { decimals?: number }) {
  const [value, setValue] = useState('')
  return (
    <FormattedNumberField
      decimals={decimals}
      format={(raw) => raw}
      id="amount"
      inputMode="decimal"
      label="Amount"
      onValueChange={setValue}
      value={value}
    />
  )
}

describe('decimals', () => {
  it('keeps two decimal places by default', async () => {
    const user = userEvent.setup()
    render(<Field />)

    await user.type(screen.getByLabelText('Amount'), '1.239')

    expect(screen.getByLabelText('Amount')).toHaveValue('1.23')
  })

  it('never displays a decimal point or fraction digits with 0 decimals', async () => {
    const user = userEvent.setup()
    render(<Field decimals={0} />)
    const input = screen.getByLabelText('Amount')

    await user.type(input, '12.')
    expect(input).toHaveValue('12')

    await user.clear(input)
    await user.click(input)
    await user.paste('1,234.56')

    expect(input).toHaveValue('1234')
  })

  it('applies the limit when cleaning', () => {
    expect(clean('1,234.56', 0)).toBe('1234')
    expect(clean('.5', 0)).toBe('')
    expect(clean('1.239', 3)).toBe('1.239')
  })
})

describe('clean (restricted entry)', () => {
  it('rejects letters and other invalid characters', () => {
    expect(clean('12abc3')).toBe('123')
    expect(clean('-5')).toBe('5')
  })
  it('strips pasted symbols and separators', () => expect(clean('$1,000.50 %')).toBe('1000.50'))
  it('keeps one decimal point and two decimal places', () => {
    expect(clean('1.2.3')).toBe('1.23')
    expect(clean('5.555')).toBe('5.55')
    expect(clean('.5')).toBe('.5')
  })
})

describe('allowNegative', () => {
  function NegativeField({ decimals }: { decimals?: number }) {
    const [value, setValue] = useState('')
    return (
      <FormattedNumberField
        allowNegative
        decimals={decimals}
        format={(raw) => (raw === '' ? '' : `formatted ${raw}`)}
        id="amount"
        inputMode="decimal"
        label="Amount"
        onValueChange={setValue}
        value={value}
      />
    )
  }

  it('keeps a leading minus sign, only first and only once', () => {
    expect(clean('-', 2, true)).toBe('-')
    expect(clean('-12.50', 2, true)).toBe('-12.50')
    expect(clean('--1-2-', 2, true)).toBe('-12')
    expect(clean('12-', 2, true)).toBe('12')
    expect(clean('1-2.5', 2, true)).toBe('12.5')
    expect(clean('-$1,000.50', 2, true)).toBe('-1000.50')
    expect(clean('$-5', 2, true)).toBe('-5')
    expect(clean('-.5', 2, true)).toBe('-.5')
    expect(clean('-1.239', 2, true)).toBe('-1.23')
    expect(clean('-12.9', 0, true)).toBe('-12')
  })

  // The iOS decimal keypad has no minus key.
  it('asks for a keyboard with a minus key and stays right aligned', () => {
    render(<NegativeField />)
    const input = screen.getByLabelText('Amount')

    expect(input).toHaveAttribute('inputmode', 'text')
    expect(input).toHaveClass('text-right', 'tabular-nums')
  })

  it('keeps the caller’s keypad when negative amounts are not allowed', () => {
    render(<Field />)

    expect(screen.getByLabelText('Amount')).toHaveAttribute('inputmode', 'decimal')
  })

  it('drops the minus sign unless asked for', () => {
    expect(clean('-12.50')).toBe('12.50')
    expect(clean('-12.50', 2, false)).toBe('12.50')
  })

  it('never displays characters that cannot form a value, and formats on blur', async () => {
    const user = userEvent.setup()
    render(<NegativeField />)
    const input = screen.getByLabelText('Amount')

    await user.type(input, 'a-1b2-.5-x9')
    expect(input).toHaveValue('-12.59')

    await user.clear(input)
    await user.click(input)
    await user.paste(' -$1,234.567 %')
    expect(input).toHaveValue('-1234.56')

    await user.tab()
    expect(input).toHaveValue('formatted -1234.56')
  })
})

describe('focus selection', () => {
  function Between({ format, initial }: { format: (raw: string) => string; initial: string }) {
    const [value, setValue] = useState(initial)
    return (
      <>
        <button type="button">Before</button>
        <FormattedNumberField
          format={format}
          id="amount"
          inputMode="decimal"
          label="Amount"
          onValueChange={setValue}
          value={value}
        />
        <button type="button">After</button>
      </>
    )
  }

  const kinds = [
    ['currency', formatCurrency, '1000', '$1,000.00'],
    ['percentage', formatPercent, '5.5', '5.50%'],
    ['whole-number', formatWholeNumber, '10000', '10,000'],
  ] as const

  const field = () => screen.getByLabelText<HTMLInputElement>('Amount')
  const selection = () => [field().selectionStart, field().selectionEnd]

  it.each(kinds)('Tab selects the whole plain %s value, so typing replaces it', async (_kind, format, initial, idle) => {
    const user = userEvent.setup()
    render(<Between format={format} initial={initial} />)
    expect(field()).toHaveValue(idle)

    await user.tab()
    await user.tab()

    expect(field()).toHaveValue(initial)
    expect(selection()).toEqual([0, initial.length])
    await user.keyboard('7')
    expect(field()).toHaveValue('7')
  })

  it.each(kinds)('Shift+Tab selects the whole plain %s value', async (_kind, format, initial) => {
    const user = userEvent.setup()
    render(<Between format={format} initial={initial} />)
    screen.getByRole('button', { name: 'After' }).focus()

    await user.tab({ shift: true })

    expect(field()).toHaveValue(initial)
    expect(selection()).toEqual([0, initial.length])
  })

  // The order a real browser can use for Tab, which user-event does not: select, then focus.
  it.each(kinds)('keeps a %s value that was already fully selected on arrival', (_kind, format, initial, idle) => {
    render(<Between format={format} initial={initial} />)

    act(() => {
      field().setSelectionRange(0, idle.length)
      field().focus()
    })

    expect(field()).toHaveValue(initial)
    expect(selection()).toEqual([0, initial.length])
  })

  it.each(kinds)('a click leaves the %s value unselected', async (_kind, format, initial) => {
    const user = userEvent.setup()
    render(<Between format={format} initial={initial} />)

    await user.click(field())

    expect(field()).toHaveValue(initial)
    expect(field().selectionStart).toBe(field().selectionEnd)
  })
})

describe('formatCurrency', () => {
  it('defaults to $0 when empty', () => expect(formatCurrency('')).toBe('$0'))
  it('groups thousands and shows two decimals', () => {
    expect(formatCurrency('500000.5')).toBe('$500,000.50')
    expect(formatCurrency('1000')).toBe('$1,000.00')
  })
  it('leaves invalid input as typed', () => expect(formatCurrency('12.345')).toBe('12.345'))
})

describe('formatWholeNumber', () => {
  it('shows 0 when empty', () => {
    expect(formatWholeNumber('')).toBe('0')
    expect(formatWholeNumber('   ')).toBe('0')
  })
  it('groups thousands with no symbol or decimals', () => expect(formatWholeNumber('10485760')).toBe('10,485,760'))
  it('drops leading zeros', () => expect(formatWholeNumber('007')).toBe('7'))
  // An over-long entry is rejected by validation, but must still be shown as the digits entered.
  it('keeps every digit of a very long number', () => {
    expect(formatWholeNumber('12345678901234567891')).toBe('12,345,678,901,234,567,891')
  })
  it('keeps anything that is not digits only as typed', () => {
    expect(formatWholeNumber('12.50')).toBe('12.50')
    expect(formatWholeNumber('-5')).toBe('-5')
    expect(formatWholeNumber('1,000')).toBe('1,000')
    expect(formatWholeNumber('abc')).toBe('abc')
  })
})

describe('whole-number entry', () => {
  function WholeNumberField() {
    const [value, setValue] = useState('')
    return (
      <FormattedNumberField
        decimals={0}
        format={formatWholeNumber}
        id="amount"
        inputMode="numeric"
        label="Amount"
        onValueChange={setValue}
        value={value}
      />
    )
  }

  it('never displays typed or pasted non-digits, and groups the digits on blur', async () => {
    const user = userEvent.setup()
    render(<WholeNumberField />)
    const input = screen.getByLabelText('Amount')

    await user.type(input, '-a$ 1,2%+0 00')
    expect(input).toHaveValue('12000')
    await user.tab()
    expect(input).toHaveValue('12,000')

    await user.click(input)
    expect(input).toHaveValue('12000')
    await user.clear(input)
    await user.paste('$12,500')
    expect(input).toHaveValue('12500')

    await user.clear(input)
    await user.paste('12.50')
    expect(input).toHaveValue('12')

    await user.clear(input)
    await user.tab()
    expect(input).toHaveValue('0')
    expect(input).toHaveClass('text-right', 'tabular-nums')
  })
})

describe('formatPercent', () => {
  it('shows two decimals and a percent sign', () => {
    expect(formatPercent('5.5')).toBe('5.50%')
    expect(formatPercent('6')).toBe('6.00%')
  })
  it('keeps empty and invalid input as typed', () => {
    expect(formatPercent('')).toBe('')
    expect(formatPercent('abc')).toBe('abc')
  })
})

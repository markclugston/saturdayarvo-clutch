import { useState, type ComponentProps } from 'react'
import { FloatingField } from '@/components/ui/floating-field'

type InputProps = Extract<ComponentProps<typeof FloatingField>, { as?: 'input' }>

const plainNumber = /^\d+(\.\d{0,2})?$|^\.\d{1,2}$/

function group(value: string): string {
  const [whole = '0', fraction = ''] = value.split('.')
  return `${Number(whole).toLocaleString('en-US')}.${fraction.padEnd(2, '0')}`
}

/** `500000.5` -> `$500,000.50`; empty -> `$0`. Anything that is not a plain 2dp number is shown as typed. */
export function formatCurrency(raw: string): string {
  const text = raw.trim()
  if (text === '') {
    return '$0'
  }
  return plainNumber.test(text) ? `$${group(text)}` : raw
}

/** `10485760` -> `10,485,760`; empty -> `0`. Anything that is not digits only is shown as typed. */
export function formatWholeNumber(raw: string): string {
  const text = raw.trim()
  if (text === '') {
    return '0'
  }
  // BigInt, so a very long entry is not rounded on screen.
  return /^\d+$/.test(text) ? BigInt(text).toLocaleString('en-US') : raw
}

/** `5.5` -> `5.50%`; empty stays empty. Anything that is not a plain 2dp number is shown as typed. */
export function formatPercent(raw: string): string {
  const text = raw.trim()
  if (text === '' || !plainNumber.test(text)) {
    return raw
  }
  const [whole = '0', fraction = ''] = text.split('.')
  return `${Number(whole)}.${fraction.padEnd(2, '0')}%`
}

/**
 * Restricted entry (WEB-001): drops every character that cannot form a valid value, including pasted
 * symbols ($ , % and spaces), keeps one decimal point and at most `decimals` decimal places (no point
 * at all when 0), so the draft always holds a plain number and invalid characters never render. A
 * minus sign is kept only with `allowNegative`, once, and only ahead of every digit and point.
 */
export function clean(value: string, decimals = 2, allowNegative = false): string {
  const kept = value.replace(/[^\d.-]/g, '')
  const sign = allowNegative && kept.startsWith('-') ? '-' : ''
  const stripped = kept.replace(/-/g, '')
  const dot = stripped.indexOf('.')
  if (dot === -1) {
    return `${sign}${stripped}`
  }
  const whole = stripped.slice(0, dot)
  if (decimals === 0) {
    return `${sign}${whole}`
  }
  const fraction = stripped.slice(dot + 1).replace(/\./g, '').slice(0, decimals)
  return `${sign}${whole}.${fraction}`
}

type FormattedNumberFieldProps = Omit<InputProps, 'value' | 'onChange'> & {
  value: string
  format: (raw: string) => string
  onValueChange: (raw: string) => void
  /** Most decimal places that can be typed; 0 for currencies such as JPY. */
  decimals?: number
  /**
   * Lets a leading minus sign be typed, for amounts that may be below zero. Replaces `inputMode`
   * with the text keyboard, because the iOS decimal keypad has no minus key.
   */
  allowNegative?: boolean
}

/** Shows the formatted value while idle and the plain number while editing. */
export function FormattedNumberField({
  value,
  format,
  onValueChange,
  onFocus,
  onBlur,
  decimals = 2,
  allowNegative = false,
  inputMode,
  ...rest
}: FormattedNumberFieldProps) {
  const [focused, setFocused] = useState(false)
  return (
    <FloatingField
      {...rest}
      inputMode={allowNegative ? 'text' : inputMode}
      numeric={allowNegative || undefined}
      onBlur={(event) => {
        setFocused(false)
        onBlur?.(event)
      }}
      onChange={(event) => onValueChange(clean(event.currentTarget.value, decimals, allowNegative))}
      onFocus={(event) => {
        // Swapping in the plain value would drop the selection Tab makes, leaving typed characters
        // appended. The swap is made here, at once, so a selection made before or after this
        // handler covers the plain value. A click arrives without one and keeps its caret.
        const input = event.currentTarget
        const allSelected = input.value !== ''
          && input.selectionStart === 0 && input.selectionEnd === input.value.length
        input.value = value
        if (allSelected) {
          input.select()
        }
        setFocused(true)
        onFocus?.(event)
      }}
      value={focused ? value : format(value)}
    />
  )
}

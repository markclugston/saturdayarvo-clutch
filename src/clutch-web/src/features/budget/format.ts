import { formatCurrencyAmount } from '@/lib/formatCurrencyAmount'

export function money(amount: string): string {
  return formatCurrencyAmount(amount)
}

const MONTH_NAMES = ['Jan', 'Feb', 'Mar', 'Apr', 'May', 'Jun', 'Jul', 'Aug', 'Sep', 'Oct', 'Nov', 'Dec']

/** `2026-11-14` -> `14 Nov 2026`. */
export function dateText(date: string): string {
  return `${Number(date.slice(8, 10))} ${MONTH_NAMES[Number(date.slice(5, 7)) - 1]} ${date.slice(0, 4)}`
}

/** A decimal string as whole cents, so money is compared and subtracted exactly. */
export function cents(amount: string): bigint {
  const [whole = '0', fraction = ''] = amount.split('.')
  return BigInt(whole) * 100n + BigInt(fraction.padEnd(2, '0').slice(0, 2))
}

/** The difference `budget - total` as a plain decimal string with a sign when below zero. */
export function variance(budget: string, total: string): string {
  const difference = cents(budget) - cents(total)
  const absolute = (difference < 0n ? -difference : difference).toString().padStart(3, '0')
  return `${difference < 0n ? '-' : ''}${absolute.slice(0, -2)}.${absolute.slice(-2)}`
}

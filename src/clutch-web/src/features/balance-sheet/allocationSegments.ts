import type { BalanceSheetLine } from '@/lib/api/schemas'
import { shareText } from './shareText'

/** The ring never has more segments than it has colours. */
export const MAX_SEGMENTS = 6

export type AllocationSegment = {
  name: string
  /** A decimal string, like every amount. */
  amount: string
  /** Whole percent of Total Assets: "17%". */
  share: string
  /** Of the whole ring, 0 to 1. */
  fraction: number
  /** Which `chart-category-n` colour it uses, 1 to 6. */
  index: number
}

/** An amount as a whole number of its smallest unit, so sums are exact. */
export function wholeUnits(amount: string): bigint {
  return BigInt(amount.replace('.', ''))
}

/** Writes whole units back as an amount with the given number of decimals. */
export function amountOf(units: bigint, decimals: number): string {
  if (decimals === 0) {
    return String(units)
  }
  const digits = String(units).padStart(decimals + 1, '0')
  return `${digits.slice(0, -decimals)}.${digits.slice(-decimals)}`
}

/**
 * The ring's segments: an asset with value each, in the order given (largest first); above 6 assets, the 5
 * largest and one "Other" holding the rest, so the ring never has an "Other" of one asset (064 FR-011).
 */
export function allocationSegments(lines: BalanceSheetLine[], total: string): AllocationSegment[] {
  const valued = lines.filter((line) => wholeUnits(line.amount) > 0n)
  const whole = wholeUnits(total)
  const decimals = total.split('.')[1]?.length ?? 0
  const fractionOf = (units: bigint) => (whole > 0n ? Number((units * 1_000_000n) / whole) / 1_000_000 : 0)

  const shown = valued.length > MAX_SEGMENTS ? valued.slice(0, MAX_SEGMENTS - 1) : valued
  const segments = shown.map((line, position) => ({
    name: line.name,
    amount: line.amount,
    share: shareText(line.amount, total),
    fraction: fractionOf(wholeUnits(line.amount)),
    index: position + 1,
  }))

  if (shown.length < valued.length) {
    const rest = valued.slice(shown.length).reduce((sum, line) => sum + wholeUnits(line.amount), 0n)
    const amount = amountOf(rest, decimals)
    segments.push({
      name: 'Other',
      amount,
      share: shareText(amount, total),
      fraction: fractionOf(rest),
      index: MAX_SEGMENTS,
    })
  }

  return segments
}

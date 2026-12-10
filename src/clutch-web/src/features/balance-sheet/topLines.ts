import type { BalanceSheetLine } from '@/lib/api/schemas'
import { amountOf, minorUnits } from './allocationSegments'

/** The most lines a list shows: the 5 largest, then Other. */
export const MAX_LINES = 6

export type ShownLine = Omit<BalanceSheetLine, 'kind'> & { kind: BalanceSheetLine['kind'] | 'other' }

/**
 * The lines a list shows, largest first: all of them up to 6; above that, the 5 largest and one "Other" that
 * adds up the rest, so the list never has an "Other" of one line (064).
 */
export function topLines(lines: BalanceSheetLine[]): ShownLine[] {
  if (lines.length <= MAX_LINES) {
    return lines
  }
  const shown = lines.slice(0, MAX_LINES - 1)
  const rest = lines.slice(MAX_LINES - 1)
  const decimals = rest[0]!.amount.split('.')[1]?.length ?? 0
  const amount = amountOf(rest.reduce((sum, line) => sum + minorUnits(line.amount), 0n), decimals)
  return [...shown, { kind: 'other', id: null, name: 'Other', amount }]
}

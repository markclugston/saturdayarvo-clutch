import type { CashDeltaChart } from '@/lib/api/schemas'

/** A chart of consecutive months from Jan 2024, one per delta. */
export function chartOf(deltas: string[], currencyCode = 'AUD'): CashDeltaChart {
  return {
    currencyCode,
    months: deltas.map((delta, index) => ({
      month: `${2024 + Math.floor(index / 12)}-${String((index % 12) + 1).padStart(2, '0')}`,
      total: '150.00',
      delta,
    })),
  }
}

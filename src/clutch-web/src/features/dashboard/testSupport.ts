import type { CashDeltaChart } from '@/lib/api/schemas'

export const EVERYDAY = '550e8400-e29b-41d4-a716-446655440001'
export const LOAN = '550e8400-e29b-41d4-a716-446655440002'

/** A chart of consecutive months from Jan 2024, one per delta; the loan has no available balance. */
export function chartOf(deltas: string[], currencyCode = 'AUD'): CashDeltaChart {
  return {
    currencyCode,
    accounts: [
      { id: EVERYDAY, description: 'Everyday' },
      { id: LOAN, description: 'Home Loan' },
    ],
    months: deltas.map((delta, index) => ({
      month: `${2024 + Math.floor(index / 12)}-${String((index % 12) + 1).padStart(2, '0')}`,
      total: '150.00',
      delta,
      accounts: [
        { accountId: EVERYDAY, availableBalance: null, balance: '100.00' },
        { accountId: LOAN, availableBalance: '50.00', balance: '-500.00' },
      ],
    })),
  }
}

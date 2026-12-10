import type { BalanceSheet, BalanceSheetCurrency } from '@/lib/api/schemas'

type Totals = BalanceSheetCurrency['latest']

const totals = (month: string, totalAssets: string, totalLiabilities: string, netPosition: string): Totals =>
  ({ month, totalAssets, totalLiabilities, netPosition })

/** The months ending Nov 2026, oldest first (13 from Nov 2025 for 13 values); `null` leaves a month with no data. */
export function trendOf(values: (string | null)[]): BalanceSheetCurrency['trend'] {
  return values.map((netPosition, index) => {
    const months = 2026 * 12 + 10 - (values.length - 1 - index)
    const month = `${Math.floor(months / 12)}-${String((months % 12) + 1).padStart(2, '0')}`
    if (netPosition === null) {
      return { month, totalAssets: null, totalLiabilities: null, netPosition }
    }
    // Liabilities are a tenth of the net position (at least 1.00), so the totals add up to it.
    const liabilities = Math.max(1, Math.round(Math.abs(Number(netPosition)) / 10))
    const decimals = netPosition.split('.')[1]?.length ?? 0
    return {
      month,
      totalAssets: (Number(netPosition) + liabilities).toFixed(decimals),
      totalLiabilities: liabilities.toFixed(decimals),
      netPosition,
    }
  })
}

const FULL_TREND = trendOf(Array.from({ length: 13 }, (_, index) => `${1_760_000 + index * 60_000}.00`))

export const PROPERTY_ID = '00000000-0000-4000-8000-000000000011'
export const SUPER_ID = '00000000-0000-4000-8000-000000000012'
export const LOAN_ID = '00000000-0000-4000-8000-000000000021'
export const CARD_ID = '00000000-0000-4000-8000-000000000022'

/** The 064 spec's sample: Nov 2026 totals of $3,774,354.94 and $1,257,499.19 against Oct 2026. */
export const sampleSheet: BalanceSheetCurrency = {
  currencyCode: 'AUD',
  latest: totals('2026-11', '3774354.94', '1257499.19', '2516855.75'),
  prior: totals('2026-10', '3779617.61', '1314061.59', '2465556.02'),
  assets: [
    { kind: 'asset', id: PROPERTY_ID, name: 'Property', amount: '2574842.80' },
    { kind: 'asset', id: SUPER_ID, name: 'Superannuation', amount: '654280.55' },
    { kind: 'savings', id: null, name: 'Savings', amount: '126877.84' },
  ],
  liabilities: [
    { kind: 'account', id: LOAN_ID, name: 'Home Loan Offset', amount: '872416.32' },
    { kind: 'account', id: CARD_ID, name: 'Credit Card', amount: '385082.87' },
  ],
  trend: FULL_TREND,
}

export const sampleBalanceSheet = (sheets: BalanceSheetCurrency[] = [sampleSheet]): BalanceSheet =>
  ({ month: '2026-11', sheets })

/** A sheet with no data at all (064 research R3). */
export const emptySheet: BalanceSheetCurrency = {
  currencyCode: 'AUD',
  latest: totals('2026-11', '0.00', '0.00', '0.00'),
  prior: null,
  assets: [],
  liabilities: [],
  trend: trendOf(Array.from({ length: 13 }, () => null)),
}

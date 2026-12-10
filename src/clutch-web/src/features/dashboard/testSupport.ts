import type { AssetNetPosition, CashDeltaChart } from '@/lib/api/schemas'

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

/** The 061 spec's sample asset (US1, US2): better off by $531,829, 58% debt; its newest month is Nov 2026. */
export const specAsset: AssetNetPosition = {
  name: 'Gympie Property',
  currencyCode: 'AUD',
  latestValuation: { value: '1594000.00', valuationDate: '2026-09-01' },
  debt: '-925815.00',
  months: [
    { month: '2026-10', position: '-130000.00', income: '2000.00', expense: '4000.00' },
    { month: '2026-11', position: '-136356.00', income: '2000.00', expense: '8356.00' },
  ],
}

/** An asset's net position months, oldest first from Jan 2026: each is [position, income, expense]. */
export function assetNetPositionOf(
  months: [position: string, income: string, expense: string][],
  changes: Partial<AssetNetPosition> = {},
): AssetNetPosition {
  return {
    name: 'Rental Unit',
    currencyCode: 'AUD',
    latestValuation: { value: '420000.00', valuationDate: '2026-09-01' },
    debt: '0.00',
    months: months.map(([position, income, expense], index) => ({
      month: `2026-${String(index + 1).padStart(2, '0')}`,
      position,
      income,
      expense,
    })),
    ...changes,
  }
}

/** A properties response body (068). */
export const propertiesOf = (assets: AssetNetPosition[] = [specAsset]) => ({ assets })

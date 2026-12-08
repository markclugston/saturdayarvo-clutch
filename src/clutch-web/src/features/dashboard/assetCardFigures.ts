import type { AssetNetPosition } from '@/lib/api/schemas'

const placesOf = (amount: string) => amount.split('.')[1]?.length ?? 0

/** A decimal string as a whole number of units of 10 to the -`places`. */
const units = (amount: string, places: number) =>
  BigInt(amount.replace('.', '')) * 10n ** BigInt(places - placesOf(amount))

const size = (value: bigint) => (value < 0n ? -value : value)

/** The reverse of `units`; BigInt has no negative zero, so neither does the text. */
function decimal(value: bigint, places: number): string {
  const digits = String(size(value)).padStart(places + 1, '0')
  const fraction = places > 0 ? `.${digits.slice(-places)}` : ''
  return `${value < 0n ? '-' : ''}${digits.slice(0, digits.length - places)}${fraction}`
}

/**
 * What the asset card shows, from the exact decimal strings (061 data-model.md). `debtAmount` is what is
 * owed as a positive figure; the shares are whole percentages adding to 100.
 */
export function assetCardFigures({ latestValuation, debt, months }: AssetNetPosition) {
  const latest = months.at(-1)
  const position = latest?.position ?? '0'
  const value = latestValuation?.value ?? null
  const places = Math.max(...[position, debt, value ?? '0'].map(placesOf))
  const invested = -units(position, places)
  const owed = -units(debt, places)
  const figures = {
    cashInvested: decimal(invested, places),
    debtAmount: decimal(owed, places),
    latestMonth: latest?.month ?? null,
  }
  if (value === null) {
    return {
      ...figures,
      valuation: null, betterOffBy: null, better: null, equity: null, debtShare: null, equityShare: null,
    }
  }

  const worth = units(value, places)
  const betterOffBy = worth - invested - owed
  // In this order, so a $0 valuation never divides. The division rounds half up.
  const debtShare = owed <= 0n ? 0 : owed >= worth ? 100 : Number((owed * 200n + worth) / (worth * 2n))
  return {
    ...figures,
    valuation: value,
    betterOffBy: decimal(betterOffBy, places),
    better: betterOffBy >= 0n,
    equity: decimal(worth - owed, places),
    debtShare,
    equityShare: 100 - debtShare,
  }
}

/** An amount in the asset's currency, rounded to whole units, half away from zero (061 FR-013). */
export function wholeAmount(amount: string, currencyCode: string): string {
  const places = placesOf(amount)
  const value = units(amount, places)
  const one = 10n ** BigInt(places)
  const rounded = (size(value) * 2n + one) / (one * 2n)
  const text = new Intl.NumberFormat(undefined, {
    style: 'currency',
    currency: currencyCode,
    currencyDisplay: 'narrowSymbol',
    minimumFractionDigits: 0,
    maximumFractionDigits: 0,
  }).format(rounded)
  return value < 0n && rounded > 0n ? `-${text}` : text
}

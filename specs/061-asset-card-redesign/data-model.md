# Data Model: Asset Card Redesign

No schema or API change. Input is one `AssetNetPosition` from the dashboard read (`specs/058-asset-net-position-chart/contracts/dashboard-api.md`): `latestValuation` (nullable, `value` ≥ 0), `debt` (≤ 0), `months[]` (`position`, `income`, `expense`), `currencyCode`.

All derivations live in `src/clutch-web/src/features/dashboard/assetCardFigures.ts`, a pure function of the asset. Arithmetic is on the exact decimal strings; rounding to whole units happens only on the shown amount.

## AssetCardFigures

| Field | Derivation | Notes |
|---|---|---|
| `cashInvested` | −(latest `months[].position`); `0` with no months | Spec Key Entities; may be negative (FR-004 edge case) |
| `debtAmount` | −`debt` | ≥ 0 (FR-007) |
| `valuation` | `latestValuation.value`, or `null` | |
| `betterOffBy` | `valuation − cashInvested − debtAmount`; `null` without a valuation | equals 058 Net Position |
| `better` | `betterOffBy ≥ 0`; `null` without a valuation | drives badge and section title (FR-002, FR-005) |
| `equity` | `valuation − debtAmount`; `null` without a valuation | may be negative |
| `debtShare` | see Shares; `null` without a valuation | whole percent 0–100 |
| `equityShare` | `100 − debtShare` | |
| `latestMonth` | latest `months[].month`, or `null` | chart heading "Total As At" (FR-008) |

## Shares

Applied in order, so a $0 valuation never divides (FR-006, spec clarification):

1. `debtAmount = 0` → `debtShare = 0`.
2. `debtAmount ≥ valuation` → `debtShare = 100`.
3. Otherwise `debtShare = round(debtAmount ÷ valuation × 100)`, clamped to 0–100.

The bar's widths use the same `debtShare` / `equityShare`, so text and bar agree.

## Rounding

- Card amounts (FR-013): rounded to whole units, half away from zero, then formatted at no decimal places in the asset's currency by `wholeAmount` (`formatCurrencyAmount` always shows the currency's decimal places).
- `betterOffBy`: explicit sign (`+` when ≥ 0, `−` when negative); the sentence uses its magnitude.
- `debtShare`: half away from zero.
- Chart popup: full precision via the existing `signedAmount` (FR-010).

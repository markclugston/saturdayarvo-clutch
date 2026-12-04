# Data Model: Savings System Asset

## Account value (moved, unchanged)

The account value rule of 049, now shared by Savings and Net Position: `AccountValue.Of(balance?, available?)`.

| Balance | Available | Value |
|---|---|---|
| none | any | 0 |
| ≥ 0 | any | balance |
| < 0 | none | balance |
| < 0 | amount | balance + amount |

Moves out of `NetPosition` (private `AccountValue`) into `src/Clutch.API/Domain/Assets/Savings.cs`; `NetPosition` calls it.

## Savings (calculated, never stored)

`Savings.Calculate(IReadOnlyList<SavingsAccount>) → IReadOnlyList<SavingsLine>`, pure domain code.

| Input `SavingsAccount` | Meaning |
|---|---|
| `CurrencyCode` | the account's currency |
| `Balance`, `BalanceDate` | latest transaction balance on or before the bound (research R1), by date then sequence; null if none |
| `Available`, `AvailableDate` | latest available amount on or before the bound; null if none |

| Output `SavingsLine` | Rule |
|---|---|
| `CurrencyCode` | one line per currency held in accounts, ordered by code; `AUD` (first supported currency) when there are no accounts |
| `Amount` | sum of account values (above) that are > 0; never negative (FR-003) |
| `AsOf` | latest of `BalanceDate`/`AvailableDate` across accounts whose value is > 0; null when none is |

`Savings.Total(IEnumerable<decimal> accountValues)` = sum of values > 0. Net Position uses it at each month end (FR-009), so Total Assets = other assets' month-end valuations + `Savings.Total(...)`. The arithmetic equals 049 FR-005, so every Net Position, Total Liabilities and Cash at Bank figure is unchanged (SC-005).

Worked examples (AUD): spec edge cases; User Story 1 accounts give 3,000 + 500 + 0 + 0 = 3,500.00.

## Asset (changed)

| Field | Change |
|---|---|
| `NameKey` | new, `nvarchar(100)`, required, `Latin1_General_100_BIN2`; set to `NameKey.For(Name)` whenever `Name` is set (`Asset.Update`) |
| Index | new unique `IX_Assets_OwnerUserId_NameKey (OwnerUserId, NameKey)` |

Name rules (server `AssetValidator` plus service check; browser `assetDraft.ts`), applied to the trimmed name, after the existing required and length rules:

| Rule | Field key / message |
|---|---|
| `NameKey.For(name) == NameKey.For("Savings")` | `name`: "This name is reserved for the system Savings asset" |
| Another of the owner's assets (not this one) has the same `NameKey` | `name`: "An asset with this name already exists" |

The reserved rule is checked first. Saving an asset with its own unchanged name is accepted.

## Migration `AssetNameKeys`

- Up: add `NameKey` nullable; backfill every row with `CategoryNameKey.BackfilledKey` (via `EXEC`, as `NameKeys`); make it non-null; create the unique index.
- Down: drop the index, then the column.
- No rename or data change (spec Q3). The unique index fails to create if duplicates exist; quickstart lists the pre-check query.

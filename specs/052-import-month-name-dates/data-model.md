# Data Model: Import Date and Number Format Detection

## ImportMapping (`Application/Imports/ImportMapping.cs`, stored as `CsvFileConfigurations.MappingJson`)

| Field | Change |
|---|---|
| `dateFormat` | Unchanged type (text, required). Must be a supported date format below. |
| `numberFormat` | **Removed.** Not written, not read; a value in incoming or stored JSON is ignored. |
| All other fields | Unchanged. |

`SchemaVersion` stays `1`: the remaining JSON is a subset of version 1.

## Supported date formats

Stored value = order pattern with month token `MM` (number), `MMM` (three-letter English name) or `MMMM` (full English name), and year token `yyyy` or `yy`. FR-001 order (used for the default) is order, then month token in the order above, then `yyyy` before `yy`.

| Order | Patterns (with `MM`, `yyyy`) | Label prefix |
|---|---|---|
| 1 | `yyyy-MM-dd` | Year-Month-Day |
| 2 | `dd/MM/yyyy` | Day/Month/Year |
| 3 | `MM/dd/yyyy` | Month/Day/Year |
| 4 | `dd-MM-yyyy` | Day-Month-Year |
| 5 | `MM-dd-yyyy` | Month-Day-Year |
| 6 | `dd.MM.yyyy` | Day.Month.Year |
| 7 | `yyyyMMdd` | YearMonthDay |

3 orders × 5 separators × 3 month tokens × 2 year tokens = 90 values (e.g. `dd-MMM-yy`, `yyyyMMMMdd`, `MM/dd/yy`). Legacy `d/M/yyyy` and `M/d/yyyy` stay accepted by validation but are never detected or offered.

Display pattern (label suffix): tokens upper-cased, `dd`→`DD`, `MM`→`MM`, `MMM`→`MMM`, `MMMM`→`MMMM`, `yyyy`→`YYYY`, `yy`→`YY`, e.g. `Day-Month-Year (DD-MMM-YY)`.

## Date matching rules (both sides, `research.md` R1)

- Separator patterns: day and numeric month are 1–2 digits; no-separator patterns (order 7): numeric day and month exactly 2 digits.
- `yyyy`: exactly 4 digits, year ≥ 1. `yy`: exactly 2 digits, read as the latest year ≤ the current UTC year with those last two digits (FR-008, `research.md` R2).
- `MMM`: one of `Jan`…`Dec`; `MMMM`: one of `January`…`December`; letter case ignored; English only.
- The value must be a real calendar date.
- Legacy unpadded acceptance for stored `dd`/`MM` formats is part of the 1–2 digit rule above.

## Date detection (browser only)

Input: every non-empty value in the date column, in row order.

1. Candidates = all 90 formats. For each value in order, drop candidates that do not match it. If the set becomes empty at a value, the result is **Unreadable(row)** with that value's source row number.
2. If no values: **None** (nothing determined; `dateFormat` stays empty).
3. Group remaining candidates by reading (the dates every value reads as). One group → **Determined(first candidate in FR-001 order)**.
4. Otherwise → **Ambiguous(options)**: for each group, its first candidate in FR-001 order, ordered by FR-001 order, each with the first value (in row order) whose reading differs between groups and the date it reads as under that option.

## Number format detection (browser and server)

Input: every non-empty value in the mapped amount columns and balance column, row by row, amount columns before balance. Currency codes and existing amount rules (sign, minor units, groups of three) as today.

1. Candidates = the currency's formats (`CurrencyAmountFormatRegistry`), in registry order. For each value, drop candidates that do not read it. If the set becomes empty, the result is **Unreadable(row, field)**, refused with the existing `InvalidAmount` error for that row and field.
2. Otherwise **Determined(first remaining candidate)**; with no values, the registry's first format.

No ambiguous result exists (`research.md` R3).

## State in the browser mapping panel

| State | Date format | Number format |
|---|---|---|
| Saved configuration, date column unchanged | Determined (stored value) | Detected from the file |
| Column picked or changed | Detection result | Detection result |
| Ambiguous | `dateFormat` empty until the user chooses an offered option | n/a |

## Migration `RemoveImportNumberFormat`

- **Up**: `UPDATE CsvFileConfigurations SET MappingJson = JSON_MODIFY(MappingJson, '$.numberFormat', NULL) WHERE JSON_VALUE(MappingJson, '$.numberFormat') IS NOT NULL` (lax `JSON_MODIFY` with NULL deletes the key; all other text is unchanged). Bankwest seed row updated through `HasData` in `AppDbContext.cs`.
- **Down**: `JSON_MODIFY(MappingJson, '$.numberFormat', 'dot-decimal-comma-grouping')` where the key is absent, so earlier code can read every row. Lossy: rows that stored `comma-decimal-dot-grouping` come back as dot-decimal.
- `ImportReviews.MappingJson` is not migrated: reviews expire, and a stored `numberFormat` is ignored when read.

## System configuration "Macquarie Bank" (FR-013)

Added after implementation, in the `RemoveImportNumberFormat` migration. `Up` renames any user configuration keyed `MACQUARIE BANK` to `Macquarie Bank (yours)`, or `(yours 2)`, `(yours 3)` and so on where its owner already has that name, and raises its version, then inserts the system row. `Down` deletes the system row, which clears accounts that remember it; renamed configurations keep their new name.

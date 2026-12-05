# Contract: Import Mapping JSON

Applies wherever a mapping is sent or returned: import review creation, CSV file configuration save and list responses (`src/clutch-web/src/lib/api/schemas.ts`, `src/clutch-web/src/features/imports/api.ts`, `ImportMappingValidator.Parse`).

## Changes

```diff
 {
   "dateColumn": 0,
   "descriptionColumn": 1,
-  "dateFormat": "dd/MM/yyyy",          // one of 9 values
+  "dateFormat": "dd-MMM-yy",           // one of the 90 values in data-model.md, or legacy d/M/yyyy, M/d/yyyy
   "amountMode": "Signed",
   ...
-  "numberFormat": "dot-decimal-comma-grouping",   // required
   "balanceColumn": null
 }
```

- `numberFormat`: removed from requests and responses. A request that still sends it is accepted and the value ignored. Response schema (`schemas.ts`) no longer has it.
- `dateFormat` errors unchanged: missing → `"Select a date format."`; not supported → `"Select a supported date format."`.
- The `numberFormat` field errors (`"Select the number format used in this file."`, `"Select a number format supported by the account currency."`) and the `CurrencyFormatRequired` problem are removed.

## Server import errors

| Condition | Code | Row / field |
|---|---|---|
| Date does not match stored format | `InvalidDate` (unchanged) | row, `TransactionDate` |
| No currency number format reads every mapped amount and balance value | `InvalidAmount` (unchanged message per field) | first row where none fits, its field |

Account currency response keeps `amountFormats` (the browser detects from it).

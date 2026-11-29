# UI Contract: Whole-Number Fields

Behaviour is in [spec.md](../spec.md) (FR-001 to FR-010). This file holds shapes only.

## `formatWholeNumber(raw: string): string`

Exported from `src/clutch-web/src/features/mortgages/FormattedNumberField.tsx`.

| Input | Output |
|---|---|
| `''` or whitespace | `0` |
| `10485760` | `10,485,760` |
| `007` | `7` |
| any value not matching `^\d+$` | returned as typed |

Grouping uses the same locale as `formatCurrency` (`en-US`).

## Field usage

`FormattedNumberField` with `format={formatWholeNumber}`, `decimals={0}`, `inputMode="numeric"`, `allowNegative` off.

| Field | id | Draft key | Server error key |
|---|---|---|---|
| Maximum File Size (Bytes) | `max-file-size` | `maxFileSizeBytes` | `MaxFileSizeBytes` |
| Maximum Rows per Import | `max-rows` | `maxRowsPerImport` | `MaxRowsPerImport` |
| Maximum Attempts per User per Minute | `max-attempts` | `maxImportAttemptsPerUserPerMinute` | `MaxImportAttemptsPerUserPerMinute` |
| Duration (mortgage) | `${idPrefix}-duration` | `duration` | `duration` (unchanged) |

Server error keys are matched to draft keys case-insensitively.

## Import Limits field errors

| Condition | Message |
|---|---|
| Empty or 0 | `Enter a whole number of 1 or more` |
| Above 2,147,483,647 | `Enter a whole number no larger than 2,147,483,647` |
| Server error for a field | the server's first message for that key |

Errors show through `FloatingField`'s `error` prop. A server error with no matching field still shows in the form's `ErrorMessage`.

## Request

`PUT /api/admin/import-limits` body unchanged (`ImportLimitsSchema`, `src/clutch-web/src/lib/api/schemas.ts`): draft strings are sent as numbers.

## Server errors

`400` ProblemDetails, title `The import limits are invalid.`, detail `Provide positive values for all import limits.` (both unchanged), with `errors` keyed by the server error keys above. One entry per failing field.

| Field value received | Message |
|---|---|
| JSON integer from 1 to 2,147,483,647 | none (accepted) |
| JSON integer 0 or below | `Value must be positive.` (unchanged, `ImportLimits.Validate`) |
| Missing, `null`, string, boolean, fraction (`12.5`, `1.0`) or above 2,147,483,647 | `Value must be a whole number from 1 to 2147483647.` |
| Body not JSON, not an object, not `application/json`, or over 1 KiB | every field gets the message above |

Property names match case-insensitively. Nothing is saved when any field fails.

## Focus selection

Applies to every `FormattedNumberField`.

| Arrival | Selection after the plain value shows |
|---|---|
| Tab or Shift+Tab | the whole value |
| Mouse click | not the whole value; the caret is where the browser puts it |

## Preference save errors

A body with a property name, or a text value the save reads, that cannot be decoded as text (a lone surrogate or bad UTF-8) gets the endpoint's existing `400`, records the `invalid` outcome and saves nothing. A value the save ignores is not read.

| Request | Title | Detail |
|---|---|---|
| `PUT /api/preferences/navigation` | `The navigation state is invalid.` | `Choose Pinned or Unpinned.` |
| `PUT /api/preferences/loan-payoff-timeline` | `The Amortization Schedule view is invalid.` | `Choose Burndown or Schedule.` |

## View save field errors

The `PUT /api/preferences/loan-payoff-timeline` `400` above carries `errors`, one entry per failing field.

| Key | Message |
|---|---|
| `view` | `Choose Burndown or Schedule.` |
| `clientId` | `Provide a non-zero UUID in the 8-4-4-4-12 format.` |
| `clientSequence` | `Provide a whole number from 1 to 9007199254740991.` |

A body that cannot be read (not `application/json`, not JSON, not an object, over 1 KiB, or an undecodable property name) lists all three.

## Balance date

`POST /api/accounts/{accountId}/available-balances` with a `balanceDate` that cannot be decoded as text gets the existing `400` with `errors.balanceDate` = `Enter a valid date`. Property names are bound as before.

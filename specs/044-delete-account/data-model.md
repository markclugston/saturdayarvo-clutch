# Data Model: Delete Account

No tables, columns, constraints or migrations change. Existing foreign keys to `Accounts` (`Transactions`, `AccountAvailableBalances`, `ImportReviews`: `Restrict`; `Mortgages.AccountId`: `SetNull`) stay as they are.

## Delete operation (one transaction)

`ReadCommitted` transaction inside the execution strategy, steps in this order:

| # | Step | Effect |
|---|------|--------|
| 1 | Lock: no-op `ExecuteUpdate` on `Accounts` where `Id` and `OwnerUserId` match | 0 rows → 404, nothing changed (FR-007) |
| 1b | Lock: no-op `ExecuteUpdate` on `ImportReviews` where `AccountId` = account | Holds the account's import rows until commit |
| 2 | Any `ImportReviews` for the account with `State = Processing` | Yes → 409, nothing changed (FR-008) |
| 3 | Read counts and linked mortgage ids for the audit text | — |
| 4 | Delete `ImportReviews` for the account | `ImportReviewRows` go by the existing cascade |
| 5 | Delete `Transactions` for the account | — |
| 6 | Delete `AccountAvailableBalances` for the account | — |
| 7 | Update `Mortgages` where `AccountId` = account: `AccountId = null`, `Version = Version + 1` | Other fields unchanged (FR-005); an open edit of that mortgage gets the existing version conflict |
| 8 | Add the audit entry (below) | AUD-001 |
| 9 | Delete the `Accounts` row; save; commit | Any failure rolls back steps 4–9 (FR-006) |

Concurrency: an import claim (`ImportStateService.TryClaimProcessingAsync`) updates the `ImportReviews` row, and its check on the account row may read a row version without waiting when read committed snapshot is on (the Azure SQL default). So the claim is serialised by step 1b, not step 1: a claim that comes later waits on the import row's lock and then updates nothing, because the row is gone; a claim that committed first is seen in step 2. A second delete of the same account waits on step 1 and then returns 404.

## Audit entry

| Field | Value |
|-------|-------|
| `ActingUserId` | The owner |
| `OccurredAtUtc` | `TimeProvider` now |
| `EventCode` | `AccountDelete` |
| `Description` | Account id, its description (already validated to hold no account or card numbers), currency, and the counts of transactions, available balances and import reviews deleted, and the ids of the mortgages unlinked |

No amounts are recorded (SEC-003).

## Metrics

`AccountMetrics`: delete count and duration, tagged `outcome` = `success` | `not_found` | `import_processing` | `failure` (sibling `AvailableBalanceMetrics`).

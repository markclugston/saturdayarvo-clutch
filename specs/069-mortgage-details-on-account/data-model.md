# Data Model: Mortgage Details On The Account Screen

Behaviour is in [spec.md](spec.md). Field validation is unchanged from `src/Clutch.API/Domain/Mortgages/MortgageValidator.cs`, minus `name` and `accountId`.

## Account (table `Accounts`) — added columns

| Column | Type | Null | Notes |
|---|---|---|---|
| `MortgageOpeningBalance` | `decimal(19,2)` | Yes | Was `Mortgages.OpeningBalance` |
| `MortgageDisbursalDate` | `date` | Yes | Was `Mortgages.DisbursalDate` |
| `MortgageDuration` | `int` | Yes | Was `Mortgages.Duration` |
| `MortgagePaymentFrequency` | `varchar(20)` (enum as string) | Yes | Was `Mortgages.PaymentFrequency` |
| `MortgageVersion` | `int` | No, default `0` | Conflict check for mortgage saves and removes |

Constraints:

- `CK_Accounts_MortgageDetailsAllOrNone`: the four mortgage columns are all null or all non-null. A save always writes all four (the validator requires every field and an opening rate); a remove clears all four.
- `MortgageVersion` is not an EF concurrency token. Save and remove apply as one conditional update `WHERE Id = @id AND OwnerUserId = @owner AND MortgageVersion = @sent`, setting `MortgageVersion = @sent + 1`; zero rows → 409 if the account is still owned, else 404. Other account writes (description, imports) neither read nor change it.
- An account **has mortgage details** when the four columns are non-null; it is **complete** (FR-002) when it also has at least one rate change. Saved data is always complete; the rate check guards migrated rows.

Domain (`Domain/Accounts/Account.cs`): read-only properties for the five values; mortgage values reach the database only through the service's conditional update and rate-change replacement, both in one transaction.

## Interest Rate Change (table `MortgageInterestRateChanges`)

| Column | Change |
|---|---|
| `MortgageId` | Removed |
| `AccountId` | Added, `uniqueidentifier` not null, FK → `Accounts.Id`, `ON DELETE CASCADE` |
| `NewInterestRate`, `EffectiveDate`, `Id` | Unchanged |

- Unique index `(AccountId, EffectiveDate)` replaces `(MortgageId, EffectiveDate)`; a clash on save → 409, as today.
- Up to `60` per account (unchanged limit).
- Deleting an account removes its rate changes by cascade; its mortgage columns go with the row.

## Mortgage (table `Mortgages`) — removed

`Name`, `NameKey`, `AccountId`, `CreatedAtUtc`, the per-owner limit of 20 and the name index go with it (FR-005, FR-006).

## Migration `MortgageDetailsOnAccount`

Up, in order, in the migration's transaction:

1. Add the account columns (nullable, `MortgageVersion` default 0) and `MortgageInterestRateChanges.AccountId` (nullable for now).
2. Kept mortgage per account: `ROW_NUMBER() OVER (PARTITION BY AccountId ORDER BY CreatedAtUtc, Id) = 1` among rows with `AccountId IS NOT NULL`.
3. Copy each kept mortgage's four values to its account and set `MortgageVersion = 1`.
4. Set `AccountId` on the kept mortgages' rate changes; delete the rate changes of every other mortgage.
5. Insert one `Audits` row per discarded mortgage, acting user = the mortgage's owner, event code `MortgageDiscard`, description naming the mortgage (`Name`, `Id`) and why: no account, or account `<AccountId>` kept mortgage `<Id>`.
6. Make `AccountId` not null; drop the old FK, index and `MortgageId`; add the new FK, unique index and check constraint; drop `Mortgages`.

Down: restores the `Mortgages` table and `MortgageId`, recreating one mortgage per account with details (`Name` = the account description cut to 100 characters, `NameKey` from the same value, made unique by appending the account id when two clash), moves rate changes back, then drops the account columns. Discarded mortgages are not restorable by Down; restore them from the pre-deploy backup.

Migration review checks: the copy is exact (decimal precision, dates, enum strings), no audit row is updated, and the step order holds on an empty database and on one with unlinked and shared mortgages.

## Audit events (FR-009)

| Event code | When | Description names |
|---|---|---|
| `MortgageCreate` | Save on an account with no details | the account description |
| `MortgageUpdate` | Save on an account with details | the account description |
| `MortgageDiscard` | Migration, per discarded mortgage | the mortgage name and id, and the reason |
| `AccountDelete` | Account delete (existing) | "Mortgages unlinked: …" becomes "Mortgage details: removed" or "none" |

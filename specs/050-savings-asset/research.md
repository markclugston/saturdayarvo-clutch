# Research: Savings System Asset

Resolved from the code; no external research.

## R1 "Today" for the latest account data

- **Decision**: `GET /api/assets` keeps no query values. The server takes each account's latest balance and available amount dated on or before the latest date anywhere in the world (UTC+14), the bound `AssetValidator` already uses for "not in the future".
- **Rationale**: no contract change for existing callers; a balance dated today in the user's zone is never left out. Imported data is not dated ahead of today, so the bound only guards bad data.
- **Alternatives**: a required `asOf` like the Dashboard (`CashAtBankDeltaRequest.ParseAsOf`) — changes every caller and the cache key for one edge case.

## R2 How Savings is identified and protected on the server

- **Decision**: Savings is never stored. List items gain `isSystem`; Savings rows carry `id: null`. Every route that edits, deletes, leases or values an asset needs a stored id, so a request for Savings has no id that resolves and gets the existing `404 AssetNotFound`. POST and PUT refuse the name "Savings" (FR-007), so no stored asset can stand in for it.
- **Rationale**: FR-011 (always worked out from accounts) rules out a stored row; no fixed GUID means no special case in the edit, lease and delete paths.
- **Alternatives**: a stored placeholder asset per user and currency — needs seeding, migration per user, and guards in every write path.

## R3 Storage of the unique name rule

- **Decision**: `Assets` gains `NameKey` (`NameKey.For(Name)`, BIN2 collation) under a unique index `IX_Assets_OwnerUserId_NameKey`, backfilled with `CategoryNameKey.BackfilledKey`, as `20261130095746_NameKeys.cs` did for mortgages. The service checks first and maps a unique-index violation to the same name error, as `MortgageService` does.
- **Rationale**: same rule and enforcement as every other unique name in the app (`.specify/docs/code-index.md`).
- **Alternatives**: service check only — two concurrent saves could both pass.

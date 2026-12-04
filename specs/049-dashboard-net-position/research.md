# Research: Dashboard Net Position Card

Unknowns from Technical Context, resolved from the code.

## R1 Currencies with assets but no accounts

- **Decision**: A currency gets a Net Position card when any of its accounts or assets has month-end data; a currency with assets only gets the Net Position card and no Cash at Bank cards.
- **Rationale**: Cash at Bank charts come from accounts only (`src/Clutch.API/Domain/Dashboard/CashAtBankDelta.cs`), and the spec keeps those cards unchanged. Net positions are therefore a separate list in the response ([contracts/dashboard-api.md](contracts/dashboard-api.md)), so adding an asset-only currency changes no chart.
- **Alternatives**: Add an empty chart for asset-only currencies (would add a Cash at Bank empty state the spec does not ask for).

## R2 Account with an available amount but no balance

- **Decision**: An account with no balance on or before the month end has a balance of zero, so its value is zero (FR-004 adds the available amount only to a negative balance) and it adds to neither total.
- **Rationale**: FR-004 and the spec's assumption that a zero-or-above balance uses the balance. Cash at Bank's different rule (`Counted`) stays unchanged.
- **Alternatives**: Count the available amount as an asset (contradicts FR-004).

## R3 Same-date asset valuations

- **Decision**: No tie rule needed: `IX_AssetValuations_AssetId_ValuationDate` is unique, so each asset has one latest valuation on or before any date, as `AssetService` reads it.

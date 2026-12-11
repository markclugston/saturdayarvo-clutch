# Quickstart: Budget Review & Manual Transaction Allocation

Validation commands only. Scenarios are the spec's acceptance scenarios; shapes are in
[contracts/](contracts/) and [data-model.md](data-model.md).

## Prerequisites

- Docker running (SQL Server integration tests, real-API browser tests).
- Hook installed once: `node scripts/affected-tests.mjs --install-hook`.

## Migration

```powershell
dotnet ef migrations add BudgetReviewAllocation --project src/Clutch.API
```

Review the generated SQL: nullable `Transactions.CategoryNodeId` with `ON DELETE SET NULL`, new
`CategoryBudgets` with its check constraints, unique `(CategoryNodeId, Month)` and cascade FK.

## Server

```powershell
dotnet test tests/Clutch.API.Tests --filter "FullyQualifiedName~Budget"
```

```powershell
dotnet test tests/Clutch.API.Tests --filter "FullyQualifiedName~MetricDescriptionTests"
```

Expected: rollup (FR-005, SC-005), outgoing-only (FR-006), ownership refusals (FR-021), all-or-none
bulk (FR-015), set-null on category delete and budget cascade, budget rules and audit rows pass.

## Web

```powershell
npm --prefix src/clutch-web run test -- src/features/budget
```

```powershell
npm --prefix src/clutch-web run test:e2e -- e2e/budget-review.spec.ts
```

```powershell
npm --prefix src/clutch-web run test:e2e:style-guide
```

Expected: Stories 1–5 pass in the browser (mocked API), new lists are in `pinnedLists`, axe and focus
states pass.

## Before commit

```powershell
node scripts/affected-tests.mjs --run
```

Expected: every planned check passes (ENG-001).

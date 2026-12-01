# Quickstart: Interest-Aware Forecast Balance validation

.NET commands run from the repository root; npm commands from `src/clutch-web`. Integration runs need Docker.

## Per task

```powershell
dotnet test tests/Clutch.API.Tests --filter "FullyQualifiedName~PeriodBalances"
```

```powershell
npx vitest related src/features/mortgages/forecastBalances.ts src/features/mortgages/scheduleCalculation.ts src/features/mortgages/actualBalances.ts --run --reporter=dot
```

## Phase end

```powershell
dotnet build
```

```powershell
dotnet test
```

```powershell
npm run lint
```

```powershell
npm run typecheck
```

```powershell
npm test -- --reporter=dot
```

## Completion

```powershell
npm run test:e2e
```

```powershell
npm run test:e2e:style-guide
```

```powershell
npm run test:e2e:integration
```

```powershell
npm run build
```

```powershell
npm audit --omit=dev
```

## Expected outcomes

| Scenario | Evidence |
|---|---|
| Payment totals (FR-001, FR-002) | Domain unit tests: debt-reducing direction summed per window for debts stored negative (Incoming) and positive (Outgoing), other direction ignored, zero for empty periods, boundary dates, one per balance entry, none in fallback; integration test against SQL Server returns them for the owner and 404 for another user's account |
| Median payment (FR-003) | `forecastBalances.test.ts`: 12/26/52 windows and fewer, odd/even median rounding, zeros counted, more than half zero → blank |
| Interest and balances (FR-004 to FR-006, SC-001) | `forecastBalances.test.ts`: hand-calculated rows with falling interest, rate change mid-period blended by days, change after the last Actual Balance, zero rate, 0- and 3-decimal currencies |
| Blanks (FR-007, edge cases) | Tests: no rate, payment ≤ first interest, zero/negative last balance, last row, single balance |
| Extra payment (SC-002) | Test: adding a payment in the window never moves the zero row later |
| Matches Bank Schedule (SC-003) | Test: payments equal to `calculateSchedule` repayments from a schedule balance reach zero within one period of its final row; existing `calculateSchedule` tests pass unchanged |
| Refresh (US1-7) | Component test: changed payments, account, Details or rates change the cells without reload |
| Unchanged without a linked account (SC-005) | Existing component and style-guide tests pass |
| 500 ms at 1,560 periods (SC-004) | Component timing test |

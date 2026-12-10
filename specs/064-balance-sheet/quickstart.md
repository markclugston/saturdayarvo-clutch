# Quickstart: Balance Sheet Tab validation

Run from the repository root. Run only the tests named here, not the whole suite.

## Server

```powershell
dotnet build saturdayarvo-clutch.slnx
```

```powershell
dotnet test tests/Clutch.API.Tests --filter "FullyQualifiedName~BalanceSheet|FullyQualifiedName~AsOfDate|FullyQualifiedName~NetPosition|FullyQualifiedName~CashAtBankDelta|FullyQualifiedName~MetricDescription"
```

Expect pass. Covers: spec US3 cases (−1,000 with 400 / 1,500 / no available; positive balance), lines summing to totals, parity with `NetPosition` (SC-002), 13-month trend with nulls before first data, currencies kept apart, no-data sheet (research R3), unchanged Dashboard response, ownership (another user's rows never appear), `asOf` 400s naming `asOf`, logs without amounts or names, metric descriptions. The SqlServer-trait tests need Docker running.

## Browser (from `src/clutch-web`)

```powershell
npm run lint; npm run typecheck
```

```powershell
npx vitest run src/features/balance-sheet src/features/dashboard src/App
```

```powershell
npx playwright test e2e/balance-sheet.spec.ts e2e/navigation.spec.ts
```

```powershell
npm run test:e2e:style-guide
```

Expect pass. Covers: nav item position and current state, page title and "As of", boxes equal to card totals, lines largest first with shares and "<1%", empty cards, trend points, ring with "Other" above 6 assets, axe in both themes, pinned lists.

## Manual look (optional, not a gate)

Start the app (`README.md`), sign in, choose **Balance Sheet** and compare with [references/balance-sheet-mockup.webp](references/balance-sheet-mockup.webp); its totals should match the Dashboard Net Position card.

# Quickstart: Dashboard Properties Tab

Relevant checks only (whole-project runs are not required).

From the repository root:

```powershell
dotnet test tests/Clutch.API.Tests --filter "FullyQualifiedName~Dashboard|FullyQualifiedName~MetricDescription"
```

From `src/clutch-web`:

```powershell
npm run lint
```

```powershell
npm run typecheck
```

```powershell
npx vitest run src/lib/api/schemas.test.ts src/features/dashboard src/features/balance-sheet src/App.test.tsx
```

```powershell
npx playwright test e2e/dashboard-fit.spec.ts e2e/navigation.spec.ts e2e/balance-sheet.spec.ts
```

```powershell
npx playwright test --config playwright.style-guide.config.ts
```

```powershell
npx playwright test --config playwright.integration.config.ts e2e/dashboard.spec.ts
```

## Expected outcomes

| Scenario | Spec | Proven by |
|---|---|---|
| Strip lists Cash at Bank, Balance Sheet, Properties, Mortgages; Properties keyboard reachable, `aria-current` | US1-1/5, FR-001/006, SC-001 | `DashboardTabs.test.tsx`, `DashboardPage.test.tsx` |
| Properties shows asset cards in order; loading, error with Retry, empty message | US1-2/3/4, FR-002/004 | `PropertiesTab.test.tsx` |
| Cash at Bank shows only its two cards per currency, empty state without Net Position | US2-1/2, FR-003, SC-002 | `CashAtBankTab.test.tsx` |
| Each tab shares plot height only among its own charts | US2-3, FR-005 | `CashAtBankTab.test.tsx`, `PropertiesTab.test.tsx` |
| One-currency Cash at Bank fits 1920×913 with no vertical scroll | US2-4, FR-011, SC-007 | `dashboard-fit.spec.ts` (research.md R1) |
| Properties endpoint: 200 owner-only assets, 400 bad `asOf`, 401 signed out | US3-4/5, FR-008 | `PropertiesEndpointTests.cs`, `PropertiesRequestTests.cs` |
| Cash at Bank response has only `charts`; client schemas match both responses | US3-3, FR-007, SC-005 | `CashAtBankDeltaEndpointTests.cs`, `schemas.test.ts` |
| One tab's failed load leaves the other showing | US3-1/2, SC-004 | `DashboardPage.test.tsx` |
| Logs carry counts only; metrics described | OPS-001, SEC-003, Perf | `PropertiesLoggingTests.cs`, `CashAtBankDeltaLoggingTests.cs`, `DashboardMetricsTests.cs`, `MetricDescriptionTests.cs` |
| Balance Sheet unchanged | US2-5, FR-010 | `BalanceSheetEndpointTests.cs`, `balance-sheet.spec.ts` |
| Strip and Properties pass axe WCAG 2.2 AA, both themes, 320 px and desktop | SC-006 | `style-guide.spec.ts` |
| No `NetPositionCard`, `netPositions` or `assetNetPositions` left in Cash at Bank code | FR-009, SC-005 | `git grep -n "NetPositionCard\|netPositions\|assetNetPositions\|NetPositionItem" -- src tests` returns nothing outside Balance Sheet uses |

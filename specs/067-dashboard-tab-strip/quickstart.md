# Quickstart: Dashboard Tab Strip

Run from `src/clutch-web`. Relevant checks only (whole-project runs are not required).

```powershell
npm run lint
```

```powershell
npm run typecheck
```

```powershell
npx vitest run src/App.test.tsx src/features/dashboard src/features/balance-sheet src/features/mortgages
```

```powershell
npx playwright test e2e/navigation.spec.ts e2e/dashboard.spec.ts e2e/balance-sheet.spec.ts e2e/mortgages.spec.ts
```

```powershell
npx playwright test --config playwright.style-guide.config.ts
```

## Expected outcomes

| Scenario | Spec | Proven by |
|---|---|---|
| Navigation lists Dashboard, Accounts, Assets, Categories only, collapsed and expanded | US2, FR-005, SC-001 | `App.test.tsx`, `navigation.spec.ts` |
| Dashboard opens on Cash at Bank with today's cards and states | US1-1/2, FR-001/002 | `DashboardPage.test.tsx`, `dashboard.spec.ts` |
| Balance Sheet and Mortgages tabs show their pages; Dashboard stays current in the navigation | US1-3/4, US2-2, FR-003/004/006 | `DashboardPage.test.tsx`, `balance-sheet.spec.ts`, `mortgages.spec.ts` |
| No page `h1` on any tab; the strip leads the page and no tab takes focus on load | FR-010 | `DashboardPage.test.tsx`, `BalanceSheetPage.test.tsx` |
| Keyboard reach, focus and `aria-current` on the strip | US1-5, FR-007 | `DashboardTabs.test.tsx`, `style-guide.spec.ts` |
| Asset row → Back returns to Balance Sheet tab; account row opens account | US3-1/2, FR-009 | `navigation.spec.ts`, `balance-sheet.spec.ts` |
| Unsaved mortgage edits prompt on tab or navigation change | US3-3, FR-008 | `mortgages.spec.ts` |
| Choosing Dashboard in navigation shows Cash at Bank; sign-out resets to it | US3-4, edge cases | `App.test.tsx` |
| Strip passes axe WCAG 2.2 AA in both themes at 320 px and desktop, no page sideways scroll | FR-011, SC-004 | `style-guide.spec.ts` |

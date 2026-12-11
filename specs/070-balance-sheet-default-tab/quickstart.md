# Quickstart: Balance Sheet Default Tab

Relevant checks only (whole-project runs are not required). From `src/clutch-web`:

```powershell
npm run lint
```

```powershell
npm run typecheck
```

```powershell
npx vitest run src/features/dashboard src/App.test.tsx src/App.errorBoundary.test.tsx
```

```powershell
npx playwright test e2e/navigation.spec.ts e2e/dashboard-fit.spec.ts e2e/balance-sheet.spec.ts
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
| Strip reads Balance Sheet, Cash at Bank, Properties, Mortgages; keyboard order follows | US1-2, FR-001, SC-002 | `DashboardTabs.test.tsx`, `navigation.spec.ts` |
| First load opens Dashboard on Balance Sheet, its page shown | US1-1, FR-002, SC-001 | `App.test.tsx`, `DashboardPage.test.tsx`, `dashboard.spec.ts` |
| Choosing Dashboard in the navigation shows Balance Sheet | US1-3, FR-003 | `App.test.tsx` |
| Signing in again after sign-out opens on Balance Sheet | Edge case, FR-003 | `App.test.tsx` (sign-in reset test) |
| Other tabs open exactly as before; Cash at Bank still fits 1920×1080 | US1-4, FR-004, SC-003 | `DashboardPage.test.tsx`, `dashboard-fit.spec.ts`, `balance-sheet.spec.ts` |
| Balance Sheet at the start of the strip at 320 px; axe WCAG 2.2 AA both themes | Edge case, SC-002 | `style-guide.spec.ts` |
| No default literal left | Contract | `git grep -n "'cash-at-bank'" -- src/clutch-web/src/App.tsx` returns nothing |

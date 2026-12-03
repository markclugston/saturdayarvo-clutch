# Quickstart: Dashboard Cash At Bank Delta

From the repository root:

```powershell
dotnet build
dotnet test --filter "FullyQualifiedName~Dashboard"
dotnet test --filter "Category=SqlServer&FullyQualifiedName~Dashboard"
```

From `src/clutch-web`:

```powershell
npm run lint
npm run typecheck
npx vitest run src/features/dashboard
npm run test
npx playwright test e2e/navigation.spec.ts
npx playwright test --config playwright.integration.config.ts e2e/dashboard.spec.ts
npm run test:e2e:style-guide -- -g "Dashboard"
```

SqlServer tests and the journey test need Docker and the .NET SDK.

## Expected Outcomes

| Scenario | Check |
|----------|-------|
| $100 then $150 | That month's bar is +$50.00 (US1). |
| $150 then $120 | Bar below zero, −$30.00. |
| +$50 and −$20 accounts | Month shows +$30.00. |
| No data on month end | Latest earlier value used, even from a prior month. |
| Available 15 Mar, balance 28 Apr | April uses the 15 Mar available amount (US2). |
| Switch to available amount | Full difference in that month's bar. |
| Hover with one account lacking available amount | One line per account; missing value "-". |
| 30 months | 12 in view, newest on the left; scrolling right reaches the other 18 (US3).
| Card totals | Last completed month and the one before shown; current month nowhere (FR-013). | |
| ≤ 12 months | No scroll bar. |
| Two currencies | Two labelled charts, never summed. |
| No accounts / one month end | Empty state with its reason. |
| Bad `asOf` / other user's accounts | 400 naming `asOf`; other users' accounts never counted. |
| Both themes | Style-guide axe checks pass; Dashboard nav item above Accounts. |

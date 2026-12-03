# Quickstart: Dashboard Cash At Bank Balance Chart

From `src/clutch-web`:

```powershell
npm run lint
npm run typecheck
npx vitest run src/features/dashboard
npm run test
npx playwright test --config playwright.integration.config.ts e2e/dashboard.spec.ts
npm run test:e2e:style-guide -- -g "Dashboard"
```

The journey test needs Docker and the .NET SDK.

From the repository root, for the calculation (use `-c Release` while the API is running):

```powershell
dotnet test tests/Clutch.API.Tests --filter "FullyQualifiedName~CashAtBankDelta"
```

## Expected Outcomes

| Scenario | Check |
|----------|-------|
| $80 (first month), $100, $150 | Points at $100 and $150 only; newest on the left (US1). |
| Month with no new data | Point carries the previous month's value. |
| Negative / zero total | Point at or below zero; value `−$30.00` / `$0.00`. |
| One charted month | Single point, hoverable. |
| Hover or focus a point | Month and value shown; Escape dismisses. |
| 30 months | 12 in view; scrolling right reaches the other 18 (US2). |
| ≤ 12 months | No scroll bar. |
| Two currencies | Line card directly above the delta card for each currency, labelled, never summed. |
| Titles and order | "Cash at Bank (End of Month)" with the totals boxes, then "Cash at Bank Delta (End of Month)". |
| No accounts / one month end | Empty state with its reason on the new card. |
| Both themes | Style-guide axe checks pass. |
| Negative balance, no available amount | Counts as zero in both charts and totals (FR-009). |
| Open the app or sign in | Dashboard is shown (FR-010). |
| Dashboard, Assets, Back | Dashboard is shown again (FR-010). |
| 1920×1080 Chrome, one currency | Cards fill the height with no vertical scroll (FR-011). |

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
| Two currencies | Delta then line card for each currency, labelled, never summed. |
| Titles | "Cash at Bank Delta (End of Month)" then "Cash at Bank (End of Month)". |
| No accounts / one month end | Empty state with its reason on the new card. |
| Both themes | Style-guide axe checks pass. |

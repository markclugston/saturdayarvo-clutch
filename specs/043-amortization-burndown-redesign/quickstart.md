# Quickstart: Amortization Burndown Redesign

Run from `src/clutch-web`.

```powershell
npm run lint
npm run typecheck
npx vitest run src/features/mortgages/payoffSummary.test.ts src/features/mortgages/PayoffBoxes.test.tsx src/features/mortgages/PayoffTimeline.test.tsx src/features/mortgages/BurnDownChart.test.tsx src/features/mortgages/LoanPayoffTimeline.test.tsx src/features/mortgages/chartGeometry.test.ts
npm run test
npx playwright test --config playwright.integration.config.ts e2e/mortgages.spec.ts
npm run test:e2e:style-guide -- -g "mortgage|Mortgage|Amortization"
```

The journey tests need Docker and the .NET SDK (a real API and database).

## Expected Outcomes

| Scenario | Check |
|----------|-------|
| Ahead of schedule | Boxes match hand-calculated payoff date, interest saved and months saved (SC-004); chart shows four callouts and the green annotation; timeline shows both bars. |
| Behind schedule | Every savings value is a dash; dates, balances and rate still show (SC-003). |
| Forecast never reaches $0 | Forecast Payoff is a dash; no forecast dot or callout; Your Forecast row shows a dash. |
| Already paid off | Forecast Payoff is the first Actual Balance ≤ $0; no Forecast Balance line or legend entry. |
| No account / loading / failed | Dashes in every box; Bank Schedule only with start and Bank Payoff callouts. |
| Same-month payoff | "0 years earlier"; Estimated Interest Saved still shows an amount. |
| Both themes | Style-guide axe checks pass with no violations (SC-005). |

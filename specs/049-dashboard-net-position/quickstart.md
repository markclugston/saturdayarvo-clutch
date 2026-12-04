# Quickstart: Dashboard Net Position Card

From the repository root:

```powershell
dotnet build
dotnet test --filter "FullyQualifiedName~Dashboard"
dotnet test
```

From `src/clutch-web`:

```powershell
npm run lint
npm run typecheck
npx vitest run src/features/dashboard
npm run test
npm run test:e2e:style-guide -- -g "dashboard"
npm run test:e2e:integration -- -g "dashboard"
```

## Expected Outcomes

| Scenario | Check |
|----------|-------|
| Nov 2026 assets $842,317.56, liabilities $613,102.18; Oct $794,096.17 / $600,663.41 | Card first, "Nov 2026" under each amount, Net $229,215.38; green `+$48,221.39` `+6.1%`, red `+$12,438.77` `+2.1%`, green `+$35,782.62` `+18.5%`, each "vs Oct 2026" (US1, US2). |
| Account value cases | Each row of the table in [data-model.md](data-model.md) lands in the stated total (domain unit tests). |
| Mortgage with and without a linked account | Totals change only through the linked account's balance (endpoint integration test). |
| Asset valuation dated after the month end | Not counted; earlier valuation carried forward. |
| Liabilities fall; any amount unchanged | Liabilities green with down arrow and `−`; unchanged amber, `$0.00`, `0.0%`. |
| Previous amount zero; previous Net negative | Change shown, no percentage; percentage sign follows the change. |
| No prior-month data | Amounts only: no badge, percentage or "vs" line. |
| No month-end data | Empty state in the Net Position card. |
| Two currencies; assets-only currency | One card per currency above its Cash at Bank cards; assets-only currency has the Net Position card only (research R1). |
| Response | `netPositions` holds only the fields in [contracts/dashboard-api.md](contracts/dashboard-api.md); other user's accounts and assets never counted. |
| 1920×1080, one currency | Three boxes on one line (SC-003); charts at their smallest height and the page scrolls (FR-016). A taller screen is filled without scrolling. Narrow: boxes and badges wrap, nothing cut off. |
| Both themes | Style-guide axe checks pass for rise, fall and no-change states. |

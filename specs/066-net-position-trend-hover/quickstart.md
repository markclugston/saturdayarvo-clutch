# Quickstart: Net Position Trend Hover Panel validation

Run from the repository root. Run only the tests named here, not the whole suite.

## Server

```powershell
dotnet build saturdayarvo-clutch.slnx
```

```powershell
dotnet test tests/Clutch.API.Tests --filter "FullyQualifiedName~BalanceSheet"
```

Expect pass. Covers ([contracts/balance-sheet-api.md](contracts/balance-sheet-api.md), [data-model.md](data-model.md)): every trend item has `totalAssets`, `totalLiabilities`, `netPosition`; null together before the first data; the last item equals `latest`; assets − liabilities = net; a month with no liabilities sends `0.00`; another user's data never appears. The SqlServer-trait tests need Docker running.

## Browser (from `src/clutch-web`)

```powershell
npm run lint; npm run typecheck
```

```powershell
npx vitest run src/features/balance-sheet src/features/dashboard src/lib/api
```

```powershell
npx playwright test e2e/balance-sheet.spec.ts
```

The Dashboard journey runs against a real API, so only the integration config picks it up (needs Docker, the .NET SDK and ports 5173 and 7180):

```powershell
npx playwright test --config playwright.integration.config.ts e2e/dashboard.spec.ts
```

```powershell
npm run test:e2e:style-guide
```

Expect pass. Covers ([contracts/balance-sheet-ui.md](contracts/balance-sheet-ui.md)): hovering the Nov 2026 point shows "Nov 2026", Total Assets, Total Liabilities and Net Position equal to the three boxes; an earlier month shows its own figures; Tab to a month shows the same panel and Escape closes it; moving off the chart closes it; no panel or tab stop for a month before the first data; the panel covers the point and stays inside the chart for the newest, oldest, highest and lowest points and after scrolling at a narrow width; the sr-only table has the four columns; the Dashboard asset chart's panel is unchanged; axe in both themes with the panel open.

# Quickstart: Validate Asset Net Position Chart

Commands from `src/clutch-web/package.json` and the solution at the repository root. Integration tests need Docker (SQL Server fixture, `.specify/docs/code-index.md`).

## Server

```powershell
dotnet build
```

```powershell
dotnet test --filter "FullyQualifiedName~Dashboard|FullyQualifiedName~Assets|FullyQualifiedName~Parity"
```

Expect:
- `AssetNetPosition`: -$500 then -$500 → positions -500, -1000; then income 2000, expense 800 → 700; a month with nothing carries the position; the four direction rows in `data-model.md` each move the totals as listed (spec US1, SC-001).
- Expense account with no descriptions counts every transaction; with descriptions only case-insensitive matches; income only matching transactions.
- No card for: only income, only expense, neither, an income account without descriptions, an account on both sides, a side left only with other-currency accounts. Other-currency transactions never count (FR-001, FR-002).
- Months from the first matching month through the month before `asOf`; `asOf`'s month and later transactions excluded (FR-006).
- Latest valuation is the latest date whatever the insert order; null when none (FR-012).
- Endpoint: two users' assets never mix; two qualifying assets each get their own entry ordered by name; response has only the fields in `contracts/dashboard-api.md`; logs carry counts only.
- PUT: income entry without descriptions → 400 `incomeAccounts[i].descriptions` "Add at least one description"; same account as income and expense with no expense descriptions → 400 `expenseAccounts[i].descriptions` "Add a description: this account is also an income account", and with one it saves; the same account on two assets saves (`contracts/assets-api.md`).

## Browser

```powershell
cd src/clutch-web; npm run lint; npm run typecheck; npm test
```

Expect: parity samples (new cases), `assetCashFlowRules`, `CashFlowRules`, `AssetNetPositionChart`, `AssetFigures`, `CashAtBankBalanceChart` and `DashboardPage` tests pass.

```powershell
cd src/clutch-web; npm run test:e2e
```

Expect scenarios:
1. Qualifying asset → card titled with its name, line through each position, newest month left, 12 in view (US1).
2. Hover or focus a point → panel with month, outlay, income, expense; leave → closes (US2).
3. Asset missing a side → no card; Edit Asset, save an income account with no description → message on that field (US3).
4. Link the same account as income and expense, Save → message on the expense account (US3).
5. Valuation, Outlay, Debt and Net Position tiles sit above the chart; valuation shows the latest value and date, add a newer valuation, return → updated; none → "No valuation yet." and no Net Position; Net Position = valuation + outlay + debt, green or red (US4).
6. Narrow viewport → tiles wrap above the chart; keyboard reaches every point.

```powershell
cd src/clutch-web; npm run test:e2e:style-guide
```

Expect: axe, focus and both-theme states pass for the asset cards and the open hover panel.

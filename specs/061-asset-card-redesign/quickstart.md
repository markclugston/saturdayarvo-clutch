# Quickstart: Asset Card Redesign

Run from `src/clutch-web`.

```powershell
npm run lint
```

```powershell
npm run typecheck
```

```powershell
npm test -- src/features/dashboard
```

```powershell
npx playwright test --config playwright.integration.config.ts e2e/dashboard.spec.ts
```

```powershell
npx playwright test --config playwright.style-guide.config.ts
```

## Expected

- `assetCardFigures.test.ts`: valuation `1594000`, position `-136356`, debt `-925815` give cash invested $136,356, Better Off By +$531,829, Debt 58% $925,815, Your Equity 42% $668,185 (spec US1, US2); $0 valuation and debt-at-or-above-valuation cases follow `data-model.md` Shares.
- `AssetCard.test.tsx`: better and worse badges and sentences, no-valuation states, info tooltips by keyboard focus and Escape (US4).
- `AssetNetPositionChart.test.tsx`: area parts drawn, popup rows Cash Invested / Income / Expense, aria labels say "cash invested".
- `dashboard.spec.ts`: the card shows the spec figures, narrow viewport stacks sections, and the page text contains no "Outlay" (SC-004).
- Style-guide run: axe passes in both themes with the asset card shown.
- Repository search finds no "Outlay" in `src/clutch-web/src/features/dashboard` or `e2e`:

```powershell
Select-String -Path src/features/dashboard/*, e2e/* -Pattern 'outlay'
```

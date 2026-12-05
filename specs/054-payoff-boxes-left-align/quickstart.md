# Quickstart: Validate Left-Aligned Payoff Boxes

Run from `src/clutch-web`.

```powershell
npx vitest run src/features/mortgages/PayoffBoxes.test.tsx src/features/mortgages/LoanPayoffTimeline.test.tsx --reporter=dot
```

```powershell
npm run lint
```

```powershell
npm run build
```

```powershell
npm run test:e2e:style-guide -- style-guide.spec.ts -g "mortgages" --reporter=line
```

```powershell
npm run test:e2e:integration -- mortgages.spec.ts --reporter=line
```

```powershell
npm audit --omit=dev
```

Expected: all pass. Screenshot baselines that show the boxes differ only in box placement and width; review them before updating.

Browser assertions to cover:

- Wide screen: the three equal-width boxes share one row, the first starts at the row's left edge, neighbours are one gap apart and spare space is on the right (SC-001, SC-002).
- 320 px: every box starts at the row's left edge at one width, with no horizontal scroll.

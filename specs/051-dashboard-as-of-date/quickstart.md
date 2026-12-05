# Quickstart: Dashboard "As Of" Dates

From `src/clutch-web`:

```powershell
npm run lint
npm run typecheck
npx vitest run src/features/dashboard src/components/ui/card.test.tsx
npm run test
npm run test:e2e:style-guide -- -g "dashboard"
npm run test:e2e:integration -- -g "dashboard"
```

## Expected Outcomes

| Scenario | Check |
|----------|-------|
| Latest month Nov 2026 | Titles "Net Position", "Cash at Bank", "Cash at Bank Delta", each with "As of 30 Nov 2026" (US1). |
| Months of 28, 29, 30, 31 days | `asOfText` unit tests (SC-001). |
| Two currencies | Titles end " (CODE)"; each subtitle from that card's month. |
| No data | Empty state, no subtitle. |
| Both themes | Style-guide axe checks pass with the subtitle (SC-003). |

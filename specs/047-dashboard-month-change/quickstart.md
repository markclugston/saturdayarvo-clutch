# Quickstart: Dashboard Month Change Badges

From `src/clutch-web`:

```powershell
npm run lint
npm run typecheck
npx vitest run src/features/dashboard
npm run test
npm run test:e2e:style-guide -- -g "dashboard"
```

## Expected Outcomes

| Scenario | Check |
|----------|-------|
| Totals $100 (Sep), $105 (Oct), $133 (Nov) | Latest: green, up arrow, `+$28.00`, `vs Oct 2026`; Prior: green, `+$5.00`, `vs Sep 2026` (US1). |
| Latest total lower than the month before | Red, down arrow, `−` sign. |
| Latest total equal to the month before | Amber, no-change indicator, `$0.00` unsigned. |
| Chart with one month | Latest badge shown; Prior box has no badge and no "vs" line (FR-007). |
| Screen reader | Box reads direction word, amount and "vs" month ([contract](contracts/month-change-ui.md)). |
| 1920×1080 | Boxes side by side from the left, empty space to the right; no vertical scroll (SC-003). |
| Narrow screen | Prior box wraps below Latest, left aligned; badge wraps below a large amount; nothing cut off (US2). |
| Two currencies | Each card's badges in its own currency. |
| Both themes | Style-guide axe checks pass for the badge states. |

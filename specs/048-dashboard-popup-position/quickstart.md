# Quickstart: Dashboard Popup Covers Hovered Point

From `src/clutch-web`:

```powershell
npm run lint
npm run typecheck
npx vitest run src/features/dashboard
npm run test
npm run test:e2e:integration -- dashboard.spec.ts
npm run test:e2e:style-guide
```

## Expected Outcomes

| Scenario | Check |
|----------|-------|
| Hover each of the 12 visible months in turn | Each month's point box lies inside its panel's box (SC-001); no panel flickers (SC-003). |
| Newest month (left edge), last visible month (right edge) | Panel moved inward, fully inside the chart frame, still covering the point (FR-002, SC-002). |
| Highest and lowest points | Panel clamped to the frame's top or bottom, still covering the point. |
| Scrolled to older months, then hover | Panel covers the point at its scrolled position. |
| Tab to a month | Panel placed as on hover (FR-004). |
| Pointer moved from the point onto the panel | Panel stays for the same month. |
| Pointer moved onto a neighbouring month outside the panel | That month's panel shows over its point. |
| Escape, leaving the chart, scroll, empty state | As before ([contract](contracts/popup-position-ui.md)). |
| Both themes | Style-guide axe checks pass. |

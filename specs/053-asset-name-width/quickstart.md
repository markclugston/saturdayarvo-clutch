# Quickstart: Wider Asset Names

From `src/clutch-web`:

```powershell
npm run lint
```

```powershell
npm run typecheck
```

```powershell
npm test
```

```powershell
npm run build
```

```powershell
npx playwright test --config playwright.style-guide.config.ts
```

Expected: all pass. The browser tests cover, in both themes:

- 1920 wide: a 100-character mixed-case name is not cut (FR-002), and the name column is no wider than its names (FR-001).
- 1280 wide: long names grow until the description is at its 12rem minimum, with no sideways list scroll.
- 1024 and 320 wide: a long name shows at least 14rem, stays on one line and does not wrap valuations or actions (FR-003 to FR-005).
- The Savings label stays on one line beside its name.

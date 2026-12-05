# Validation: Wider Asset Names

**Date**: 2026-12-06

## Changes During Implementation (User Direction)

1. The name column is as wide as its names need and no wider; it grows until the description is at its minimum. The 12rem minimum was chosen during implementation.
2. Valuation looked squashed: the Valuation and actions columns keep about their earlier width (at least 18% and 9% of the list).

## Security Review (SEC-001)

Separate pass over the full diff, run by the implementing agent (no separate reviewer agent).

- Scope: class names and wrapper elements in `AssetsPage.tsx`, plus tests. No endpoint, auth, input, secret, logging or dependency change; no third-party UI code; no unsafe HTML.
- `npm audit --omit=dev`: 0 vulnerabilities.
- Findings: none.

## UI Compliance Checklist (WEB-001)

| Item | Result | Evidence |
|---|---|---|
| Only tokens used | PASS | Lint |
| No borders or divider lines on layout containers | PASS | Lint, review of diff |
| Transitions and reduced motion | PASS | Lint; none added |
| Surface hierarchy | PASS | Browser tests |
| Existing primitives, none restyled | PASS | Review; the System chip gains only no-shrink and no-wrap layout classes |
| Floating labels | N/A | No fields |
| Title Case and sentence case | PASS | No text changed |
| Formatted entry fields | N/A | No fields |
| Right-aligned numbers and headers | PASS | Lint, component and browser tests |
| Navigation expand/collapse | PASS | Unchanged; `navigation.spec.ts` |
| No pure black or white in Dark | PASS | Browser tests |
| Both themes verified | PASS | Browser tests; screenshots viewed at 1920 (Light, Dark) and 1024 (Light) |
| WCAG 2.2 AA and contrast | PASS | Browser tests (axe) |
| Visible focus ring | PASS | Browser tests |
| Status not by colour alone | PASS | No status change |
| Lists: structure matches Assets list | PASS | Assets is the reference; only column widths changed |
| Lists: scrolling | PASS | Pinned-list browser tests |
| Lists: actions, dialog, states | PASS | Component and browser tests |
| Lists: differences approved | PASS | No difference introduced |

## Quality Gates (ENG-001)

| Gate | Result |
|---|---|
| Lint, typecheck, build | PASS (build warns of a chunk over 500 kB) |
| Unit and component tests | 2353 of 2354 passed; one timing assertion in `AmortizationScheduleAccount.test.tsx` took 501ms against 500ms, and its file passed 26 of 26 on rerun |
| Style-guide browser tests (`-g assets`) | PASS, 100 |
| `assets.spec.ts`, `navigation.spec.ts` | PASS, 48 |
| Dependency audit | PASS |

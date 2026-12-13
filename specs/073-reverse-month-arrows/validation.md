# Validation: 073 Budget Month Arrows, Heading And Breadcrumb

Date: 2026-12-13

## Gates

`node scripts/affected-tests.mjs --run` on the final code (only documentation changed afterwards):

| Step | Result |
|---|---|
| Web build (`tsc -b`, `vite build`) | Passed |
| Lint (changed files) | Passed |
| Unit tests related to the changed files | Passed |
| Browser specs, mocked API (`budget-review.spec.ts`, `navigation.spec.ts`) | Passed |
| Style guide (budget) | Passed |

`npm audit --omit=dev`: 0 vulnerabilities.

Month-change feedback within 500 ms: `BudgetPage.test.tsx` asserts "Loading Budget…" shows as soon as the month changes.

**Observed earlier**: in one earlier style-guide run, four budget pinned-list tests exceeded the 30 s
test timeout. All four passed when rerun alone (14–18 s each) and in the final run. No layout
assertion failed; the cause is taken to be machine load, which was not proven.

**Screenshot baselines (T011)**: there are no Budget baselines and no Budget state needed a change,
so nothing was regenerated.

## Scope (ARC-001)

The source diff touches only the files in plan.md Project Structure.

## Review passes

- Security (diff, OWASP Top 10): no findings. UI layout and button handlers only; no endpoint, input,
  dependency, secret or data handling change. Category names still render as escaped React text.
- Seed data check: no schema change.
- Roadmap check: no roadmap items completed.

## UI compliance checklist

Screenshots of the overview, a subcategory, a focused breadcrumb link and a 375 px width were taken
in Light and Dark with a temporary spec (not kept).

| Item | Result |
|---|---|
| Only tokens used | Pass (lint) |
| No borders or divider lines on layout containers | Pass (lint; none added) |
| Transitions, durations, easing; reduced motion | Pass (none added) |
| Surface hierarchy | Pass (unchanged; screenshots) |
| Built from existing primitives | Pass (`PageHeading`, `Button`; breadcrumb classes moved unchanged) |
| Cards | Not applicable (no card changed) |
| Floating labels | Not applicable (no field) |
| Title Case | Pass ("Budget", "Next Month", "Previous Month") |
| Formatted %, $ and whole-number fields | Not applicable |
| Numeric right alignment | Not applicable (no numbers changed) |
| Navigation expand/collapse unchanged | Pass (`navigation.spec.ts`) |
| Dark theme has no pure black or white | Pass (style guide) |
| Both themes verified | Pass (screenshots) |
| WCAG 2.2 AA (axe) and contrast | Pass (style guide, both themes; `budget-review.spec.ts`) |
| Visible focus ring | Pass (style guide; screenshots) |
| Status not by colour alone | Pass (arrow limits use the `disabled` state, unchanged) |
| Lists: structure matches Assets list | Not changed |
| Lists: scrolling | Not changed (pinned-list tests passed) |
| Lists: actions and states | Not changed |
| Lists: approved differences | None |

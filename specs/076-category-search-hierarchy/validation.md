# Validation: 076 Category Search Hierarchy

## UI compliance (WEB-001, T006)

Surface checked: the filtered category listbox, from a row pill and the selected-transactions bar. Evidence run on
2026-12-19: `node scripts/affected-tests.mjs --run` (below). The style-guide Budget states include the picker unfiltered
in both themes. The filtered list was also captured in Light and Dark from a row pill and checked with axe by a
temporary browser spec (2 passed, then removed); both screenshots were inspected.

| Checklist item | Result | Evidence |
|---|---|---|
| Only tokens used | Pass | Lint (`clutch/style-tokens`); no class changed |
| No borders or divider lines on layout containers | Pass | No layout container added or changed; lint |
| Transitions and reduced motion | Pass (unchanged) | No motion added |
| Surface hierarchy | Pass | Style-guide Budget picker states |
| Existing primitives and variants | Pass | Option markup unchanged |
| Cards | Not applicable | No card changed |
| Floating labels | Not applicable | No form field added; the search box is unchanged |
| Title Case and sentence case | Pass (unchanged) | No text added |
| Shared formatted fields | Not applicable | No entry field |
| Right alignment of list numbers and their headers | Not applicable | No numbers |
| Navigation behaviour unchanged | Pass | No navigation code changed; `navigation.spec.ts` passed |
| Dark theme has no pure black or white | Pass | Style-guide Dark states; Dark screenshot |
| Both themes verified (screenshots) | Pass | Light and Dark filtered screenshots |
| WCAG 2.2 AA and contrast | Pass | axe in the style-guide states and on the filtered list in both themes |
| Visible focus ring | Pass | Style-guide Budget states; seen on the search box in both screenshots |
| Status not conveyed by colour alone | Pass (unchanged) | Current category keeps `font-medium` and `aria-selected` |
| Lists: structure, header, row lines, cells, footer | Not applicable | The picker is a listbox (plan) |
| Lists: pinned scrolling | Not applicable | As above |
| Lists: edit and remove buttons, confirmations, states | Not applicable | As above |
| Lists: differences from §12 approved in the plan | Not applicable | No list changed |

## Scope and performance (T007)

- The diff holds only the five files in plan.md Project Structure, plus this feature's documents.
- Filtering is synchronous over the loaded summary. Move progress within 500 ms is still covered by
  `budget-review.spec.ts` ("shows progress within 500 ms while a move is saved"), which passed. Filtering itself was
  not timed.

## Quality gates (T008)

`node scripts/affected-tests.mjs --run`, 2026-12-19, on the final source:

| Step | Result |
|---|---|
| Ticked tasks have their test files | Passed |
| Web build | Passed |
| Lint (5 changed files) | Passed |
| Unit tests related to the changed files | Passed |
| Browser specs, mocked API (`budget-review.spec.ts`, `navigation.spec.ts`) | Passed |
| Style guide (budget) | Passed |

`npm audit --omit=dev`: 0 vulnerabilities.

Rerun after T009 (restores one space in the `CategoryTone` line of `budgetTree.ts`; no behaviour change), 2026-12-19:

| Step | Result |
|---|---|
| Ticked tasks have their test files | Passed |
| Web build | Passed |
| Lint (5 changed files) | Passed |
| Unit tests related to the changed files | Passed |
| Browser specs, mocked API (`budget-review.spec.ts`, `navigation.spec.ts`) | Passed (carried over from the run above) |
| Style guide (budget) | Passed (carried over from the run above) |

The browser and style-guide results are carried over, by the user's decision, from the T008 run above. T009 adds one
space to a type declaration, so the built app those steps test is unchanged. The rerun of those two steps was stopped,
not completed. The pre-commit hook needs a complete run on the final tree, or the user's explicit approval to
`--waive` those two steps for that commit.

Tests seen to fail before the code: the nine `filterPickerOptions` cases, four picker tests and the browser test. The
scenario 5 and scenario 7 picker tests passed before the change, because the old filter already listed only the match
and restored the full list; they guard that behaviour.

## Security (self-review, not independent)

The plan marks SEC-001 and SEC-004 not applicable and has no security review task. The implementer read the diff: the
search text stays in the browser, category names render as React text, and no request, endpoint, log or dependency
changed. No findings. No independent review was run.

# Validation: Dashboard Cash At Bank Balance Chart

Date: 2026-12-03. Reviews were separate passes by the implementing agent, not by a second reviewer.

## Security Review (T013, SEC-003)

No findings over the full diff.

- Access, endpoints, input: none added or changed; the card renders the owner's existing response data.
- Injection and unsafe HTML: values and months render as React text and attributes; no raw HTML.
- Sensitive data: nothing new is logged, sent or stored.
- Secrets: none; test data is synthetic.
- Dependencies and third-party UI code: none added; `npm audit --omit=dev` reports none.

## UI Compliance Checklist (T014)

| Item | Result |
|------|--------|
| Only tokens used | Pass (lint) |
| No borders on layout containers | Pass (lint, review) |
| Transitions and reduced motion | Pass (none added) |
| Surface hierarchy | Pass (style-guide states, screenshots) |
| Existing primitives, none restyled | Pass (`Card`, `CardTitle`) |
| Floating labels | N/A (no form fields) |
| Title Case and sentence case | Pass (review) |
| Formatted entry fields | N/A (no entry) |
| Right alignment of numeric entry and list numbers | N/A (no entry or list) |
| Navigation expand/collapse unchanged | Pass (`navigation.spec.ts`) |
| No pure black or white in dark theme | Pass (style-guide) |
| Both themes verified | Pass (`dashboard-line*` screenshots; light 1440 and dark 1024 viewed) |
| WCAG 2.2 AA (axe) and contrast | Pass (style-guide, both themes); line contrast against the card by review |
| Visible focus ring | Pass (style-guide focus sweep) |
| Status not by colour alone | Pass (position against the zero line and signed text) |
| Lists (four items) | N/A (no list or table) |

## Quickstart And Quality Gates (T015)

| Check | Result |
|-------|--------|
| `npm run lint`, `npm run typecheck`, `npm run build` | Pass (existing chunk size warning) |
| `npm run test` | Pass (2138) |
| `npm audit --omit=dev` | None |
| `dashboard.spec.ts` (real API) | Pass |
| Style-guide `-g dashboard` | Pass (36) |
| `navigation.spec.ts` | Pass (37) |

Dashboard screenshot baselines were regenerated: the title and new card change the existing
`dashboard-chart`, `-empty`, `-hover` and `-large` images, and `dashboard-line*` images are new.

User Story 2 tests were written with the User Story 1 tests and passed on the first
implementation, so they were not seen to fail on their own.

## Phase 5 (2026-12-04): Negative Balances, Landing Page, Fit

Security review (separate pass over the diff by the implementing agent): no findings. No endpoint,
query, input, logging or dependency change; the calculation change is domain only, and the landing
page change alters which page renders for an already authenticated user.

UI checklist: results above still hold for the smaller charts and totals boxes (lint, style-guide
states in both themes, light 1920 screenshot viewed). No new items apply.

| Check | Result |
|-------|--------|
| Dashboard .NET tests (`-c Release`, SqlServer included) | Pass (36); 3 failed before the change |
| `npm run lint`, `npm run build`, `npm audit --omit=dev` | Pass |
| `npm run test` | Pass (2138) |
| Mocked browser specs: `navigation`, `accounts-validation`, `error-boundary`, `startup`, `assets` | Pass |
| Style-guide `-g "accounts\|dashboard\|sign-in\|account \|header logo"` | Pass (110), includes the 1920×919 fit test |
| Style-guide, other screens | Not run, although their route from the landing page changed |
| Real-API journeys (`playwright.integration.config.ts`) | **Not run**: port 7180 was in use by a running Clutch.API |


Fill the height (FR-011): plots now grow to the room in the content panel. Lint, build, `npm run test`
(2138) and style-guide `-g dashboard` (40, including the fill test at 919 and 1050 px high, both
themes) pass; the fill test failed before the change. Dashboard screenshot baselines were
regenerated. The style-guide and journey runs not made above are still not made.

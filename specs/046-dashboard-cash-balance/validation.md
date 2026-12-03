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

## Phase 6 (2026-12-04): Convergence

These results replace the "Not run" rows above.

| Check | Result |
|-------|--------|
| Real-API journeys, all (`playwright.integration.config.ts`) | Pass (48): 41 first run; 7 failed on test navigation to Accounts, were fixed and passed on `--last-failed` |
| Style-guide, all states | 759 passed, 1 timed out (`valuations card stops with a margin`, Light, 1024); it passed on rerun |
| Mocked browser specs, all (`playwright.config.ts`) | Pass (65) |
| `npm run test` | Pass (2139), including the Dashboard to Assets to Back test |
| `npm run lint`, `npm run build`, `npm audit --omit=dev` | Pass |
| Dashboard .NET tests | Pass (36, Phase 5; calculation unchanged since) |

Security review: the later changes (`usePlotHeight.ts`, plot sizing, test and record updates) add no
input, request, logging or dependency. No findings.

### UI Compliance Checklist (Phases 5 and 6)

| Item | Result |
|------|--------|
| Only tokens used | Pass (lint) |
| No borders on layout containers | Pass (lint, review) |
| Transitions and reduced motion | Pass (none added; plot resizing is not animated) |
| Surface hierarchy | Pass (style-guide) |
| Existing primitives, none restyled | Pass |
| Floating labels | N/A (no form fields) |
| Title Case and sentence case | Pass (no new text) |
| Formatted entry fields | N/A (no entry) |
| Right alignment of numeric entry and list numbers | N/A (no entry or list changed) |
| Navigation expand/collapse unchanged | Pass (`navigation.spec.ts`) |
| No pure black or white in dark theme | Pass (style-guide) |
| Both themes verified | Pass (style-guide; light fill screenshot viewed) |
| WCAG 2.2 AA (axe) and contrast | Pass (style-guide) |
| Visible focus ring | Pass (style-guide) |
| Status not by colour alone | Pass (unchanged) |
| Lists (four items) | N/A (no list or table changed) |

## Phase 7: Card Order And No Delta Hover Panel (FR-001, FR-012)

| Check | Result |
|-------|--------|
| `npm run lint`, `npm run build`, `npm run test` (2134) | Pass |
| Style-guide `-g dashboard`, both themes, with axe, focus and fill checks | Pass (36); `dashboard-hover*` states and baselines removed |
| `navigation.spec.ts` | Pass (37) |
| `dashboard.spec.ts` (real API), updated for this change | **Not run**: port 7180 in use by a running Clutch.API |

UI checklist: unchanged from Phase 6 (no new tokens, primitives, text or motion). Security review: no
findings; code was removed and cards reordered.

## Phase 8: Convergence

Real-API journeys, all (`playwright.integration.config.ts`), run after the Phase 7 changes: Pass (48),
replacing the "Not run" row above. Records brought in line with FR-001 and FR-012; no code changed.

## Phase 9: Unused Response Data (FR-013)

The endpoint shape test and the schema acceptance test failed before the change.

| Check | Result |
|-------|--------|
| `dotnet build -c Release` | Pass, no warnings |
| `CashAtBankDelta*` .NET tests (SqlServer included) | Pass (37) |
| `npm run lint`, `npm run build`, `npm audit --omit=dev` | Pass (existing chunk size warning) |
| `npm run test` | Pass (2134) |
| Style-guide `-g dashboard` | Pass (36) |
| `dashboard.spec.ts` (real API) | Pass |

No visible UI change, so the UI checklist results above stand.

Query review (separate pass, DOT-002):

- Shape: the accounts query now projects `Id`, `CurrencyCode` only; owner filter and `AsNoTracking` kept.
- SQL: `SELECT [a].[Id], [a].[CurrencyCode] FROM [Accounts] AS [a] WHERE [a].[OwnerUserId] = @ownerUserId`; the balance and available amount queries are unchanged.
- Indexing: served by the existing `OwnerUserId` index; no change needed.
- Round trips: three set-based queries, all needed, no per-row lookups.
- Bottlenecks: none introduced. No audit row is read, updated or deleted.

Security review (separate pass over the diff): no findings. The response discloses less; route,
authorization, owner filtering, input validation and logging are unchanged; no dependency change.

## Phase 10: Convergence

The new `App.test.tsx` case for signing in at the root URL after an expired session failed before
the change; the `/assets` case already passed.

| Check | Result |
|-------|--------|
| `dotnet list saturdayarvo-clutch.slnx package --vulnerable --include-transitive` | Pass: no vulnerable packages in `Clutch.API` or `Clutch.API.Tests` |
| `npm run lint`, `npm run build`, `npm audit --omit=dev` | Pass (existing chunk size warning) |
| `npm run test` | Pass (2136) |
| Mocked browser specs: `navigation`, `startup`, `error-boundary`, `accounts-validation` | Pass (55) |
| Real-API journeys: `accounts-import`, `mortgages`, `accounts-delete`, `dashboard` | Pass (14) |

Style-guide states were not rerun and the UI checklist results above stand: no markup or style changed.

Security review (separate pass over the diff by the implementing agent): no findings. Page and
selected-account state is now also cleared when a session expires; no request, input, logging or
dependency change.

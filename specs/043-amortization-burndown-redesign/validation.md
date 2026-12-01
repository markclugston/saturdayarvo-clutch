# Validation: Amortization Burndown Redesign

**Date**: 2026-12-01 | Commands: [quickstart.md](quickstart.md) | Nothing is committed.

## Alignment (WEB-001)

Box values and chart callout figures are left aligned, to match [reference.png](reference.png)
(user, 2026-12-01: "Left, like the image"). This first conflicted with WEB-001. The user then had
the constitution amended (1.12.0, same day): entry controls must be right aligned; displayed values
may be left aligned. The conflict is closed. The list standard and `clutch/numeric-align` are
unchanged and still right align list and table cells.

## Comparison with the reference image (T025, SC-002)

Compared by the implementing agent: the style-guide card screenshots (ahead and behind, both
themes, desktop and 320 px) against `reference.png`. Light colours were sampled from the image and
darkened where text needs contrast; Soft Dark uses equivalents. The first build, made before the
image was available, was then changed to match it: colours and opacities, a green tint under the
Bank Schedule up to the Forecast Payoff, axis steps and lines, year labels, chart height, dot and
callout style, box layout, heading size and the single-line timeline rows.

**Remaining differences**

| Difference | Reason |
|---|---|
| Labels and headings are in Title Case; the image uses sentence case | FR-012, WEB-001 and the user's instruction |
| The view switch sits at the heading's right | FR-001 |
| Icons are the app's outline icons; the image's bar chart and coin stack are filled | Existing icon library (`lucide-react`) |
| Fonts, card surface and heading weight are the app's | Style guide tokens and type sizes |
| Callouts and the interest saved move with the data, so their spots can differ | FR-006: no overlap, inside the chart |
| Behind schedule and Soft Dark are not in the image | Built from the spec |

## Tests first

The `payoffSummary.ts` tests (T002) failed before the module existed and passed after it. The
other tests were written with their implementation and were not first run against the old code.

## Changes to earlier behaviour and decisions

- With one Actual Balance the area from the Disbursal Date is still drawn. The spec's edge case said
  it was not, "as today", which the code contradicted. The user chose to keep the area on
  2026-12-01; the spec is corrected.
- The Actual and Forecast lines share one green area. The first build drew the forecast area
  fainter, as the spec then asked; the user reported the step ("it should all seem like one area").
- The chart caption was changed in the code from "interest saved" to "Interest Saved"; the spec,
  style guide and tests follow it.
- A balance at or below $0 now draws no Forecast Balance (FR-015). Tests that expected a $0 forecast
  after such a balance are updated.
- From the reference image, the balance axis now steps to the first round figure above the largest
  balance (up to seven steps, not four quarters of a rounded maximum), year labels are equal steps
  from the Disbursal Date, and the chart is taller on wide screens (FR-008 updated).
- `BurnDownChart` takes `balances` and `summary` and no longer takes the account, Duration, Payment
  Frequency or rate changes, which only served its own query.
- The 027 check that the forecast colour is distinct from the status colours is replaced: the new
  blue is close to `info`. The three series colours are still checked as distinct from each other.
- Estimated Interest Saved can be negative when the payoff is on or ahead of schedule but earlier
  balances were above the Bank Schedule. It shows as a negative amount ("-$600"); the spec does not
  cover this case.
- At 320 px the chart still scales its 2:1 drawing to the card, as before, so its axis labels and
  callouts are too small to read there. The boxes, timeline and text alternative carry the same
  values.

## Quality gates (T026)

| Gate | Result |
|---|---|
| `npm run lint` | Pass |
| `npm run typecheck` | Pass |
| `npm run test` | Pass, 2061 of 2061 in 83 files (includes the quickstart's six files) |
| `npm run build` | Pass; chunk-size warning |
| `npm audit --omit=dev` | Pass, 0 vulnerabilities |
| Real API browser: `mortgages.spec.ts` | Pass, 7 of 7 |
| Mocked browser: `error-boundary.spec.ts`, `navigation.spec.ts` | Pass, 44 of 44 |
| Style guide `-g "mortgage\|Mortgage\|Amortization"` with `STYLE_SCREENSHOTS=1` | Pass, 204 of 204 |

The style-guide group also passed without `STYLE_SCREENSHOTS` before the reference image changes;
after them it was run with screenshots on, which includes the same checks. The whole browser suites
were not run: the test cadence (`clutch-frontend`) allows only the affected tests. The quickstart's
browser commands were corrected: `mortgages.spec.ts` runs only under the integration config. That
run logs cancelled preference requests as server errors when a page reload aborts them; no .NET code
changed.

| Scenario | Evidence |
|---|---|
| Ahead of schedule (SC-004) | `payoffSummary.test.ts`; `mortgages.spec.ts` boxes, callouts and timeline against a hand calculation |
| Behind schedule (SC-003) | `LoanPayoffTimeline.test.tsx`, `mortgages.spec.ts`, style-guide behind state |
| Never reaches $0, paid off, same month | `payoffSummary.test.ts`, `PayoffBoxes.test.tsx`, `PayoffTimeline.test.tsx`, `BurnDownChart.test.tsx` |
| No account, loading, failed | `payoffSummary.test.ts`, `LoanPayoffTimeline.test.tsx`, `BurnDownChart.test.tsx` |
| Both themes (SC-005) | Style-guide axe, contrast and screenshot tests; `mortgages.spec.ts` axe |

**Screenshot baselines**: 52 updated and 20 added under `e2e/style-guide.spec.ts-snapshots/`, all of
the mortgage Burndown.

### Rerun after the one-area and caption changes

| Gate | Result |
|---|---|
| `npm run lint`, `npm run typecheck`, `npm run build` | Pass; chunk-size warning |
| `npm run test` | Pass, 2061 of 2061 in 83 files; the two new area tests failed before the change |
| `npm audit --omit=dev` | Pass, 0 vulnerabilities |
| Style guide `-g "mortgage\|Mortgage\|Amortization"` with `STYLE_SCREENSHOTS=1` | 203 of 204; "waits 2 s for a saved view ... within 250 ms" (019 SC-006) missed its timing once, then passed 6 of 6 run alone |
| Real API browser: `mortgages.spec.ts` | Pass, 7 of 7, on spare ports (7190, 5190) because a dev session held 7180 and 5173 |

The mocked error and navigation journeys were not rerun after these changes.

## Security and dependency review (T024)

A separate pass over the full diff by the implementing agent; no second reviewer. The later
reference image changes are styling, axis and layout code only, with no change to any row below.

| Check | Result |
|---|---|
| Access control, authentication, CSRF | No endpoint, request or access rule added or changed |
| Input validation (SEC-004) | No input field, parameter or validation rule added or changed |
| Injection, SSRF, integrity | Values render as React text and numeric SVG attributes; no raw HTML, outbound request or deserialisation |
| Sensitive data (SEC-003) | Balances, savings and rate are derived in the browser and shown only on the signed-in user's page; nothing logged, sent or stored |
| Cost and failure | The summary is one pass over the schedule rows. Callout placement works on four labels within a fixed-height drawing |
| Secrets and dependencies | None added; `npm audit` clean; no third-party UI code (icons from the existing `lucide-react`) |
| Findings | None; no entry added to `specs/vulnerability-roadmap.md` |

## UI compliance checklist (T025)

| Item | Result | Evidence |
|---|---|---|
| Tokens only | Pass | Lint. New tokens in `index.css`; `drop-float` is the float shadow for SVG |
| No borders or divider lines on layout containers | Pass | Lint; the timeline's thin lines use `hairline-t`, its dashed uprights are drawn SVG |
| Transitions and reduced motion | Pass | Lint; none added; style-guide hover test |
| Surface hierarchy | Pass | Boxes and callouts on the `chart-panel` tint above the card; style-guide surface checks |
| Existing primitives, none restyled | Pass | Review: switch `Button` and `Tooltip` unchanged; boxes follow the stat card pattern |
| Floating labels | N/A | No field added or changed |
| Title Case and sentence case | Pass | Review: headings, box labels, legend, axis titles, callouts and row labels. The chart caption is "Interest Saved"; "N years earlier" and "vs. Bank Schedule" are values, worded by the spec |
| Shared formatted field | N/A | No %, $ or whole-number field changed |
| Right alignment (as amended by 1.12.0) | Pass | No entry control, list or table changed (lint). Box and callout figures are displayed values, left aligned |
| Navigation behaviour unchanged | N/A | No navigation code changed |
| No pure black or white in dark theme | Pass | Style-guide Dark states |
| Both themes verified (screenshots) | Pass | Style-guide baselines; compared with the reference image above |
| WCAG 2.2 AA and contrast | Pass | Style-guide axe; series, annotation, badge, callout and box contrast test. The accepted Burndown exception is unchanged |
| Visible focus ring | Pass | Style-guide focus sweep and values group test |
| Status not by colour alone | Pass | Differences carry words; the forecast line and legend sample are dashed |
| Lists: structure, scrolling, actions and states, deviations | N/A | No list added or changed |

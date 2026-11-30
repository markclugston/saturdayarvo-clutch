# Validation: Weekend Repayment Dates

**Date**: 2026-12-01 | Commands: [quickstart.md](quickstart.md) | Nothing is committed.

A debug session held the API's Debug build and ports 5173 and 7180, so it was left running: .NET
gates ran with `-c Release`, style-guide tests ran on ports 5198 and 5199, and the real-API
browser journeys ran from a temporary copy of the sources on ports 5198 and 7198.

## Tests first

The rule tests (T001, T002) and the User Story 1 tests (T005-T008, T012, T013) failed before
their implementation and passed after it. The User Story 2 tests (T016, T017) passed without a
further code change, so T018 changed nothing: the chart and Forecast Balance already read the
Bank Schedule dates.

Older tests that expected a weekend date were updated to the moved date, including
`Integration/Mortgages/PeriodBalancesTests` (1 Feb 2026 is a Sunday) and `e2e/mortgages.spec.ts`
(29 Nov 2053 is a Saturday).

## Quality gates (T022)

| Gate | Result |
|---|---|
| `dotnet build saturdayarvo-clutch.slnx -c Release` | Pass, 0 warnings, 0 errors |
| `dotnet test`, `Unit.Mortgages` and `Integration.Mortgages` (SQL Server included) | Pass, 211 of 211 |
| `dotnet list package --vulnerable --include-transitive` | Pass, none found |
| `npm run lint` | Pass |
| `npm test` | Pass, 1899 of 1899 in 80 files |
| `npx vitest run src/features/mortgages` | Pass, 507 of 507 |
| `npm run build` | Pass (includes the typecheck); chunk-size warning |
| `npm audit --omit=dev` | Pass, 0 vulnerabilities |
| Real API browser: `mortgages.spec.ts` | Pass, 6 of 6 |

## Style guide and screenshots (T019)

`style-guide.spec.ts -g "mortgage"`: 192 of 192 passed without screenshots of the full states,
then 192 of 192 with `STYLE_SCREENSHOTS=1`.

Both runs passed against the old baselines because the changed text is within the 2% pixel
tolerance. Rendering the old and new code and comparing the images showed which baselines hold a
moved date:

- **Updated (20)**: `mortgages-schedule-forecast`, `-start`, `-end`,
  `mortgages-timeline-schedule` and `mortgages-timeline-tooltip-focus`, both themes at 1024 and
  1440. Their Date column shows weekend dates moved to Monday (for example 1 May 2010 is now
  3 May 2010). The 20 tests covering them passed after the update.
- **Not updated**: Burndown images differ by 3 to 49 pixels, because points move by one or two
  days on a 30-year axis. No text changes, so the baselines stand.

## Security review (T020)

A separate pass over the full diff by the implementing agent; no second reviewer.

| Check | Result |
|---|---|
| Access control, authentication, CSRF | No endpoint or access rule added or changed |
| Input validation (SEC-004) | The rate change latest date is the moved final repayment date in both the loan form and `MortgageValidator`, with the same message; tested on both sides. Dates accepted before are still accepted |
| Parity of the date rule | Both copies pass the same sample dates, including month-end clamps and years up to 31 Dec 9999 |
| Duration limit | Unchanged in the form, the validator and `PeriodBalanceService` |
| Overflow and cost | A moved date cannot pass 31 Dec 9999 (a Friday); the move is constant time per period |
| Injection, SSRF, integrity, logging | No query, request, log or error-shape change |
| Secrets and dependencies | None added; both scans clean |
| Findings | None; no entry added to `specs/vulnerability-roadmap.md` |

## UI compliance checklist and feedback (T021)

| Item | Result | Evidence |
|---|---|---|
| Tokens only | Pass | Lint; no class added |
| No borders or divider lines on layout containers | Pass | Lint; diff review |
| Transitions and reduced motion | Pass | Lint, style-guide states |
| Surface hierarchy | Pass | Style-guide surface checks |
| Existing primitives, none restyled | Pass | No markup changed |
| Floating labels | Pass | No field added |
| Title Case and sentence case | Pass | No label or message wording changed |
| Shared formatted field | N/A | No %, $ or whole-number field changed |
| Right alignment | Pass | Lint; no numeric cell or amount changed |
| Navigation behaviour unchanged | N/A | No navigation code changed |
| No pure black or white in dark theme | Pass | Style-guide Dark states |
| Both themes verified (screenshots) | Pass | See T019 |
| WCAG 2.2 AA and contrast | Pass | Style-guide axe checks; `mortgages.spec.ts` axe |
| Visible focus ring | Pass | Style-guide focus sweep |
| Status not by colour alone | Pass | Field errors unchanged |
| Lists: structure | Pass | Schedule component tests; values only changed |
| Lists: scrolling | Pass | Style-guide schedule scrolling tests |
| Lists: row actions and states | Pass | Unchanged; component tests |
| Lists: deviations | N/A | No new difference from the list standard |
| Feedback within 500 ms | Pass | 1,560-period schedule, chart and forecast tests; hover within 100 ms in the browser |

## Convergence: missing-day roll (T023-T028)

The user found Friday 28 Feb 2025 in the schedule of a mortgage disbursed on the 29th. On 2026-12-01
they settled the rule (spec Clarifications, FR-008): a monthly day missing from the month rolls to
the 1st of the next month, even when the month's last day is a weekday, and the weekend move then
applies, so 28 Feb 2025 becomes Monday 3 Mar 2025. `FinalRepaymentDate` / `finalRepaymentDate` still
clamp, so the duration limit and the monthly fallback view are unchanged.

Tests first: the new `RepaymentDatesTests` and `repaymentDates.test.ts` samples (5 and 7 failures)
failed before the change and passed after it. Two older tests expected a clamped date and were
updated: the 31 Jan 2024 schedule and period tests now show 1 Mar and 1 May 2024.

| Gate | Result |
|---|---|
| `dotnet build saturdayarvo-clutch.slnx` | Pass, 0 warnings, 0 errors |
| `dotnet test`, `Unit.Mortgages` and `Integration.Mortgages` (SQL Server included) | Pass, 226 of 226 |
| `dotnet list package --vulnerable --include-transitive` | Pass, none found |
| `npm run lint` | Pass |
| `npm test` | Pass, 1916 of 1916 in 80 files |
| `npm run build` | Pass; chunk-size warning |
| `npm audit --omit=dev` | Pass, 0 vulnerabilities |
| Style guide `-g "mortgage"`, without and with `STYLE_SCREENSHOTS=1` | Pass, 192 of 192 each |
| Real API browser: `mortgages.spec.ts` | Pass, 6 of 6 |

No snapshot or browser assertion changed: the style-guide mortgages are disbursed on the 1st, and
the dates `mortgages.spec.ts` asserts are not missing days. The rate change range and its message
move with the rolled final date in both the server and the loan form (tested). No endpoint, input
rule or dependency changed, so the security review above still holds.

## Spec correction

The Bank Schedule assumption in [spec.md](spec.md) was too narrow: it limited amount changes to a
rate change falling between a calculated date and its moved date. Interest in a period holding a
rate change is weighted by days, so its amount also changes when either end of that period moved,
and later balances follow. For a loan disbursed 29 Nov 2023, a change on 15 Dec 2025 falls in a
period that now starts 1 Dec instead of 29 Nov, giving 28 days instead of 30.

The user approved correcting the wording on 2026-12-01, and it now says so. No code changed: it
already follows `contracts/repayment-date.md` (moved dates are the Bank Schedule period dates).
Mortgages with no rate change after disbursal have unchanged amounts.

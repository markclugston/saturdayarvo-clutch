# Validation: Dashboard Cash At Bank Delta

Date: 2026-12-03. Reviews were separate passes by the implementing agent, not by a second reviewer.

## Query Review (T032, DOT-002)

Three new `AsNoTracking` projections in `CashAtBankDeltaService`; no schema change, no audit rows touched.

| Query | Shape and generated SQL | Indexing |
|-------|-------------------------|----------|
| Accounts | `Id, Description, CurrencyCode` filtered by `OwnerUserId` (parameter) | `IX_Accounts_OwnerUserId` |
| Transaction balances | `AccountId, TransactionDate, Sequence, Balance` where balance is not null, date <= `asOf`, `EXISTS` owned account | Seeks the unique `(AccountId, TransactionDate, Sequence)` index; `Balance` is not in it, so rows are looked up or scanned |
| Available amounts | `AccountId, BalanceDate, Amount` where date <= `asOf`, `EXISTS` owned account | Covered by `IX_AccountAvailableBalances_AccountId_BalanceDate` |

Filtering is server side with no client evaluation; three round trips, none per account or row. All balance-bearing history is read, as the chart shows all of it (as `PeriodBalanceService` does per account). Not load tested; a covering index would be a schema change and was not made.

## Security Review (T033, SEC-001, SEC-003, SEC-004, OPS-001)

No findings.

- Access: the group requires authorisation; every read is scoped to the caller's accounts; another user's data is excluded (integration test). GET only, so no CSRF surface.
- Input: `asOf` is the only input; it is parsed exactly and limited to today's window, and failures are ProblemDetails naming `asOf`. There is no UI entry.
- Injection: parameterised EF queries; descriptions render as React text.
- Sensitive data: logs hold a chart count or status code only (logging test); errors carry no amounts; query cache is cleared at sign-out.
- Dependencies: no packages added; `dotnet list package --vulnerable` and `npm audit --omit=dev` report none.

## UI Compliance Checklist (T034)

| Item | Result |
|------|--------|
| Only tokens used | Pass (lint) |
| No borders on layout containers | Pass (lint, review) |
| Transitions and reduced motion | Pass (no transitions added) |
| Surface hierarchy | Pass (style-guide states, both themes) |
| Existing primitives, none restyled | Pass (`Card`, `PageHeading`, `Button`, `ErrorMessage`, `SideNavItem`) |
| Floating labels | N/A (no form fields) |
| Title Case and sentence case | Pass (review) |
| Formatted entry fields | N/A (no entry) |
| Right alignment of numeric entry and list numbers | N/A for lists and entry; hover amounts are right aligned |
| Navigation expand/collapse unchanged | Pass (`navigation.spec.ts`) |
| No pure black or white in dark theme | Pass (style-guide) |
| Both themes verified | Pass (`dashboard-*` screenshots) |
| WCAG 2.2 AA (axe) and contrast | Pass for the tested states (two accounts); see Notes |
| Visible focus ring | Pass (style-guide focus sweep) |
| Status not by colour alone | Pass (position against zero line and signed text) |
| Lists (four items) | N/A (no list or table) |

## Quickstart And Quality Gates (T035)

| Check | Result |
|-------|--------|
| `dotnet build` | Pass, no warnings |
| Dashboard and `QueryValueTests` tests, SqlServer included | Pass (54) |
| `dotnet list package --vulnerable` | None |
| `npm run lint`, `npm run build` (type check) | Pass |
| `npm run test` | Pass; one earlier run had one failure that did not recur (test name not captured) |
| `npm audit --omit=dev` | None |
| `navigation.spec.ts` | Pass (37) |
| Style-guide `-g dashboard` | Pass (20) |
| `dashboard.spec.ts` (real API) | Pass |
| SC-004 progress within 500 ms | Pass (loading state renders on first paint, component test) |

## Notes

- With many accounts the hover panel scrolls inside the card. It then takes focus (Tab from the last bar), and Up and Down still scroll it from any focused bar. The `dashboard-large` style-guide state runs axe on it in both themes.
- `asOf` is parsed by a new `QueryValue.Date`, called from the service so a rejection is logged and counted.

## Convergence Fixes (T036-T038)

| Check | Result |
|-------|--------|
| Dashboard component tests and `App.test.tsx` | Pass |
| `npm run lint`, `npm run build` | Pass |
| Style-guide `-g dashboard`, screenshots regenerated | Pass (24) |
| `dashboard.spec.ts` (real API) | Pass |

Review of the change: front end only, no new input, request, query or dependency. UI checklist results above are unchanged. The wider one-line panel covers more of the chart while shown.


## Newest First And Month Totals (T039-T042)

| Check | Result |
|-------|--------|
| Dashboard component tests and `App.test.tsx` | Pass |
| `npm run lint`, `npm run build` | Pass |
| Style-guide `-g dashboard` (axe, both themes), screenshots regenerated | Pass (24) |
| `dashboard.spec.ts` (real API), `navigation.spec.ts -g Dashboard` | Pass |
| `npm audit --omit=dev` | None |

UI checklist: totals use tokens only, follow the stat card pattern (`dl`, no border) and Title Case labels; no entry field or list added. The plot is 24px shorter so month labels stay in a 768px-high window with large amounts. Front end only; no new request, query or dependency.

## Ended Months Only (T043)

| Check | Result |
|-------|--------|
| Dashboard .NET tests, SqlServer included | Pass (35), built to a separate output folder |
| Dashboard component tests and `App.test.tsx`, lint, build | Pass |
| Style-guide `-g dashboard` | Pass (24) |
| `dashboard.spec.ts` (real API) | Not run: port 7180 held by a debug session |

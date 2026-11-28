# Validation: Account Available Balances

**Date**: 2026-11-29. The reviews below were separate passes over the full diff after
implementation, made by the implementing agent; no second reviewer was used.

## Quality Gates (T034, quickstart.md)

| Gate | Result |
|---|---|
| `dotnet build saturdayarvo-clutch.slnx` | Pass, 0 warnings |
| `dotnet test tests/Clutch.API.Tests` (all, SQL Server included) | Pass, 695 of 695; one metrics test added afterwards, see next row |
| `dotnet test --filter "FullyQualifiedName~AvailableBalance"` (after that addition) | Pass, 40 of 40 |
| `dotnet ef migrations has-pending-model-changes` | No changes pending |
| `dotnet list package --vulnerable --include-transitive` | No vulnerable packages |
| `npm run lint`, `npm run typecheck` | Pass |
| `npm test` | Pass, 1145 of 1145 |
| `npm run build` | Pass (existing warning: a chunk over 500 kB) |
| `npm run test:e2e` (mocked API) | Pass, 61 of 61 |
| `npm run test:e2e:integration` (real API, Docker) | Pass, 40 of 40 |
| `npm run test:e2e:style-guide` | Pass, 652 of 652 |
| `npm audit --omit=dev` | 0 vulnerabilities |

Failures seen and resolved during the work:

- One web run failed `AmortizationScheduleAccount.test.tsx` "within 500 ms" (a mortgage timing
  test this feature does not touch). It passed alone and in every later full run.
- The first style-guide run failed four "row control cut off" tests for the Transactions list at
  1024 px: the new side column pushed its delete button out of view. The two lists now sit side by
  side from 1280 px and stack below that; the description and Available Balance boxes sit side by
  side from 1024 px.

**Feedback within 500 ms** (Performance & Observability): `e2e/accounts-available-balance.spec.ts`
delays save and delete by 1.5 s and sees "Saving…" and "Deleting…" within 500 ms. Pass.

**Metrics**: `clutch.available_balance.create` and `.delete` (outcome counter and duration, tagged
with the outcome only), meter registered in `Program.cs`. `AvailableBalanceMetricsTests` and
`Requests_record_create_and_delete_outcomes_and_durations`. Pass.

**SC-001**: the browser journey saves its first entry within 30 s of creating the account. Pass.

## Independent Query Review (T030)

SQL captured from SQL Server 2022 with parameter values redacted.

| Operation | SQL shape | Round trips |
|---|---|---|
| List | Owned account (`Id`, `OwnerUserId`) left joined to its entries, ordered `BalanceDate DESC` | 1 |
| Create | Account `Description`, `CurrencyCode` by id and owner; `EXISTS` on (`AccountId`, `BalanceDate`) when the date is acceptable; one batch inserting the entry and audit row | 3 |
| Delete | Entry joined to its account, filtered by entry id, account id and owner; one batch deleting by primary key and inserting the audit row | 2 |

- [x] Query shape: projections only the needed columns; no client evaluation; every query is
  owner-filtered or follows an owner check on the same request.
- [x] Generated SQL reviewed (table above).
- [x] Indexing (from the schema; execution plans were not captured): the unique index
  (`AccountId`, `BalanceDate`) including `Amount` covers the list and the duplicate check. Delete
  filters on both tables' primary keys.
- [x] No N+1 or per-row lookups. The duplicate check is a second read kept on purpose, so a
  duplicate date is reported together with an amount error and expected rejections do not rely
  on an exception.
- [x] No bottlenecks outstanding. The list is unpaged, as specified: at most one entry per day per
  account.
- [x] No audit row is updated or deleted.

## Migration Review (T031)

`20261128185151_AddAccountAvailableBalances`

- [x] Data loss: none. Creates one table, one foreign key (`NO ACTION`, as
  `Transactions.AccountId`) and one unique index; changes no existing table.
- [x] Rollback: `Down` drops `AccountAvailableBalances`, losing only entries recorded by this
  feature. No backfill. `Migration_adds_the_table_and_unique_index_and_rolls_back…` runs up and
  down on SQL Server and keeps an existing audit row.
- [x] `Audit` stays append-only: the migration does not touch it.

## Security Review (T032)

| Check | Result |
|---|---|
| Access control | All three endpoints require authorization; each operation filters by owner. Foreign and unknown accounts or entries return the same 404 (tested for read, create and delete, including an entry id borrowed across accounts). |
| CSRF | Existing mutation middleware; POST and DELETE without a token are rejected (tested). |
| Injection, XSS | EF Core parameterised queries only; React rendering, no raw HTML. |
| Input validation | Only `balanceDate` and `amount` are read; currency comes from the account. Every contract rule is enforced on the server; the UI enforces the same rules, with decimal places restricted at entry. Errors name the field and disclose nothing else. |
| Sensitive data | Logs carry ids, status codes and exception type names; failed save and delete tests find no amount or account description in any captured log. Metric tags carry the outcome only. |
| Secrets | None added. |
| Dependencies | No packages added; both scans clean. |
| Third-party UI code | None added. |

No blocking findings. Observations, unchanged from sibling endpoints and not remediated here:

- POST has no endpoint-specific body limit (the server default applies), as the account endpoints.
- The financial GET sets no `Cache-Control: no-store`, as the transactions endpoint.
- A number with more than 28 significant decimals is rounded by `decimal` parsing before the
  precision rule, as for assets.

## UI Compliance Checklist (T033)

Screenshots viewed: the account page in Light at 1440 and 320 px and in Dark at 1440 and 1024 px,
and the delete dialog in Light.

| Item | Result and evidence |
|---|---|
| Only tokens used | Pass: lint |
| No borders or dividers on layout containers | Pass: lint; only shared card and list parts |
| Transitions and reduced motion | Pass: lint, style-guide browser tests; no new motion |
| Surface hierarchy | Pass: style-guide surface checks on the new states; screenshots |
| Existing primitives, none restyled | Pass: review. `Card` gained a `noValidate` type; no style change |
| Floating labels | Pass: review ("Date", "Available Balance") |
| Title Case; sentence case for body text | Pass: review |
| % and $ fields use the shared field | Pass: `FormattedNumberField` with `allowNegative`; type, paste and blur tests |
| Numbers right aligned | Pass: lint, component tests (field, cells, header) |
| Navigation behaviour unchanged | Pass: navigation browser tests |
| No pure black surface or white text in Dark | Pass: style-guide browser tests |
| Both themes verified | Pass: style-guide states in Light and Dark; screenshots |
| WCAG 2.2 AA (axe) and contrast | Pass: style-guide states, narrow layout and journey |
| Visible focus ring | Pass: style-guide focus sweep |
| Status not by colour alone | Pass: review; errors carry an icon and text |
| Lists: structure, header, lines, cells | Pass: component tests, review; no footer needed |
| Lists: `usePinnedList` scrolling | Pass: `available-balances` in `pinnedLists`, both themes |
| Lists: buttons, dialog, states | Pass: component and browser tests |
| Lists: differences approved | Pass: only the two in plan.md Complexity Tracking |

## Notes Against The Plan

- The service is registered in `Infrastructure/DependencyInjection.cs`, where services live
  (T015 named `Program.cs`). The meter and endpoints are in `Program.cs`.
- The lists stack below 1280 px, not 1024 px (see Quality Gates).
- A typed `12.` shows as a formatted amount on blur, as the mortgage currency field does;
  research.md R1 describes it as partial. A lone `-` or `.` stays as typed.
- Small shared changes: `AssetEndpoints.ToDecimal` is now `internal` and reused;
  `formatListDate.ts` is shared by the two account lists; `FloatingField` gained a `numeric` prop
  that right aligns a number entered on the text keyboard (see Convergence).

## Convergence (T035)

The iPhone decimal keypad has no minus key. With `allowNegative`, `FormattedNumberField` now asks
for the text keyboard (`inputMode="text"`) and stays right aligned; entry stays restricted. Other
fields keep their keypad. Verified by component tests on the attribute and alignment; the on-screen
keyboard itself was not tried on a device.

Gates rerun after this change (the .NET code did not change):

| Gate | Result |
|---|---|
| `npm run lint`, `npm run typecheck` | Pass |
| `npm test` | Pass, 1147 of 1147 |
| `npm run build` | Pass (same chunk-size warning) |
| `npm audit --omit=dev` | 0 vulnerabilities |
| `npm run test:e2e` (mocked API) | Pass, 61 of 61 |
| `npm run test:e2e:integration` (real API, Docker) | 38 of 40 on the full run. The two failures, in `mortgages.spec.ts`, passed when that spec was rerun serially (6 of 6). The available balance journey passed on the full run |
| `npm run test:e2e:style-guide` | 650 of 652 on the full run. The two failures (`valuations card stops with a margin…`, Dark, Assets screen) did not repeat: a parallel repeat run timed out twice in Light (10 of 12), and a serial one passed 12 of 12 |

These browser failures are intermittent, on screens whose behaviour this change does not alter, and
did not recur serially. Their cause (load or timing is likely) was not confirmed or fixed.

## Change request: one account box, one-third list (T036–T040)

The description, available balance date, amount and one "Save" now share one box
(`AccountDetailsForm.tsx`, replacing `AvailableBalanceForm.tsx`); the Available Balances list takes
one third of the lists row from `xl`. No .NET code changed.

| Gate | Result |
|---|---|
| `npm run lint`, `npm run typecheck` | Pass |
| `npm test` | Pass, 1152 of 1152 |
| `npm run test:e2e:style-guide -g "account\|available\|transactions"` | Pass, 174 of 174 (both themes: states, pinned lists, layout at 320, 1024, 1280, 1440 and 1920 px, axe at 320 px) |
| `navigation.spec.ts` (mocked API) | Pass, 36 of 36 |
| `accounts-available-balance.spec.ts` (real API, Docker) | Pass, 2 of 2 (journey with axe, 500 ms progress) |

Not rerun for this change: the full style-guide and integration suites, the production build and the dependency audit (no dependency changed).

# Validation: Asset Account Links

Run 2026-12-06.

## Quality gates

| Gate | Result |
|---|---|
| `dotnet build` | Pass, 0 warnings, 0 errors |
| Affected server tests, SQL Server ones included | 772 passed; `AssetUpdateTests` and `AssetLoggingTests` after tests were added to them: 35 passed |
| `dotnet list package --vulnerable --include-transitive` | No vulnerable packages |
| `dotnet ef migrations has-pending-model-changes` | None |
| `npm run lint`, `npm run typecheck` | Pass |
| Unit and component tests (whole Vitest run) | 2398 passed, 1 failed (an edit lease fixture in `schemas.test.ts` lacked the new fields). Fixed; that file then passed (84), and `CashFlowRules.test.tsx` after a last edit (17) |
| `npm run build` | Pass (existing chunk-size warning) |
| `npm audit --omit=dev` | 0 vulnerabilities |
| `e2e/assets.spec.ts` (mocked API) | 13 passed |
| `e2e/asset-edit-lease.spec.ts` (real API) | 2 passed |
| Style-guide browser tests, `-g asset` and `-g valuations` | 100 and 44 passed |
| Style-guide screenshots, asset edit states | `asset-edit` baselines updated, `asset-cash-flow-rules` added; the other asset states compared unchanged |

## Task notes

- T037: the refused-rule `invalid` outcome is asserted through the real service in `AssetLoggingTests`, not in `AssetMetricsTests`, where it could only repeat its own input.

## Audit (AUD-001, T038)

Asset save appends to the existing `AssetUpdate` row's text and account delete to the `AccountDelete` row's text, both inserted once. No audit row is updated or deleted.

## Query review (DOT-002, T039)

Separate pass by the implementing agent, not by a second reviewer. SQL read from EF command logging.

| Query | Result |
|---|---|
| Edit lease detail and save load | Split query: valuations and descriptions loaded separately, no cartesian product; seeks by `AssetId` |
| Account ownership at save | At most two key lookups filtered by owner, as the mortgage account link |
| Description replace | Runs only when the ordered list differs; deletes and inserts in one `SaveChanges`; at most 20 rows each way |
| Linked asset ids at account delete | Id projection only; `IX_Assets_IncomeAccountId`, `IX_Assets_ExpenseAccountId` |
| Unlink | One set-based `UPDATE` with a `CASE` per column, in the delete transaction; no per-row calls |

No audit row is updated or deleted. No findings.

## Migration review (OPS-001, T040)

`AssetCashFlowRules`

- Data loss: none on Up. Two nullable columns and one new table; no backfill.
- Rollback: Down drops the table, keys, indexes and columns. Stored rules are lost; nothing else depends on them.
- Up, Down, Up verified on SQL Server (`AssetCashFlowRulesMigrationTests`).
- The audit table is not touched.

## Security review (SEC-001, SEC-003, SEC-004, T041)

Separate pass over the diff by the implementing agent, not by a second reviewer.

- Access: the existing authorized, CSRF-protected PUT. Account ids are accepted only when the caller owns them; an account deleted after the check is refused by the foreign key.
- Input: more than 20 descriptions is refused before any entry is checked; the 64 KB limit is unchanged; queries are parameterised.
- Validation parity: shared samples hold the description rules; ownership is server only, and the UI offers only listed accounts. No gaps found.
- Sensitive data: descriptions are not logged and messages do not repeat them (`AssetLoggingTests`). Card and account numbers are refused.
- Dependencies and third-party UI code: none added.
- Findings: none open. No additions to `specs/vulnerability-roadmap.md`.

## Scope review (ARC-001, T042)

FR-001 to FR-011 only: no transaction matching, totals or profit and loss. Beyond the plan, with the user's approval on 2026-12-06 ("match the image and update the style guide"): the `hairline` and `hairline-l` utilities, the `TagField` primitive and the matching `clutch-ui-style` references.

## UI compliance checklist (WEB-001, T043)

Both themes checked by axe and by screenshots; the Light 1440 and Dark 1024 card screenshots were also inspected.

| Item | Result |
|---|---|
| Only tokens used | Pass (lint) |
| No borders or divider lines on layout containers | Pass: hairline utilities only (lint) |
| Transitions and reduced motion | Pass (lint; none added) |
| Surface hierarchy | Pass |
| Existing primitives, none restyled | Pass: `Card`, `FloatingField`, `Chip` (wrapping only), `Tooltip`, `Button`; new `TagField` |
| Floating labels | Pass for the selects; the tag field has a visible external label (plan, style guide §4) |
| Title Case labels, headings and buttons | Pass |
| %, $ and whole-number fields | Not applicable |
| Numeric alignment | Not applicable |
| Navigation behaviour unchanged | Pass (not changed) |
| No pure black surface or pure white text | Pass (style-guide tests) |
| Both themes verified | Pass |
| WCAG 2.2 AA and contrast | Pass (axe, both themes) |
| Visible focus ring | Pass (style-guide tests) |
| Status not by colour alone | Pass: panels carry headings and icons; errors carry text and an icon |
| Lists (four items) | Not applicable: no list added or changed; Valuations pinned-list tests pass |

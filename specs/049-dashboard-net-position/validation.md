# Validation: Dashboard Net Position Card

**Date**: 2026-12-05

## Deviation Found During Implementation

FR-016 and SC-003 as first written (no vertical scrolling at 1920×1080, charts never below their
smallest height) could not both be met: at a 919 px viewport the content was 197 px taller than the
panel with both plots already at 152 px. The user chose "Allow scrolling". Spec, plan, quickstart,
UI contract and tasks were updated; 046 FR-011's no-scroll requirement no longer holds at this size.

After completion the user asked for the boxes' information buttons to be removed (FR-014 deleted).
The frontend results below are from the rerun after that change.

## Query Review (T020, DOT-002)

Separate pass over the two new queries in `CashAtBankDeltaService`. Accounts, balances and
available-amount queries are unchanged.

| Check | Assets | Asset valuations |
|-------|--------|------------------|
| Query shape | `AsNoTracking`, owner filter, projects `Id`, `CurrencyCode` | `AsNoTracking`, `ValuationDate <= asOf`, owner `EXISTS`, projects three columns; no client evaluation |
| Generated SQL (captured from the integration run) | `SELECT Id, CurrencyCode FROM Assets WHERE OwnerUserId = @ownerUserId` | `SELECT AssetId, ValuationDate, Value FROM AssetValuations WHERE ValuationDate <= @date AND EXISTS (SELECT 1 FROM Assets WHERE OwnerUserId = @ownerUserId AND Id = AssetId)` |
| Indexing | Seek on `IX_Assets_OwnerUserId_CreatedAtUtc` (leading `OwnerUserId`) | `IX_AssetValuations_AssetId_ValuationDate` covers the join and date; `Value` is a key lookup, acceptable at per-user volumes |
| Round-trips | One | One; no per-asset query |
| Bottlenecks | None | Reads all of the owner's history up to `asOf`, as the balance queries do |
| Audit rows | Not touched | Not touched |

No migration.

## Security Review (T021, SEC-001, SEC-003, SEC-004)

Separate pass over the full diff.

| Check | Result |
|-------|--------|
| OWASP Top 10 | No findings: no new input, endpoint, raw SQL, HTML injection or storage |
| Authentication and authorization | Existing authorised endpoint; assets and valuations filtered by `OwnerUserId` (cross-user integration test) |
| Input validation (SEC-004) | No new input or data entry; `asOf` validation unchanged and tested. No validation gap found |
| Secrets (SEC-002) | None added |
| Sensitive data (SEC-003) | Response adds only per-currency totals and months (shape test); log adds a count only (logging test) |
| Dependencies | None added. `dotnet list package --vulnerable --include-transitive`: none. `npm audit --omit=dev`: 0 |
| Third-party UI code | None |

## UI Compliance Checklist (T022)

| Item | Result | Evidence |
|------|--------|----------|
| Only tokens used | Pass | Lint |
| No borders or divider lines on layout containers | Pass | Lint, review |
| Transitions and reduced motion | Pass | Lint; no motion added |
| Surface hierarchy | Pass | Card, tinted boxes, card-coloured icon circles; style-guide tests |
| Existing primitives, none restyled | Pass | `Card`, `CardTitle`, `StatusChip` |
| Floating labels | N/A | No form field |
| Title Case | Pass | "Net Position", "Total Assets", "Total Liabilities"; empty text in sentence case |
| %, $ and whole-number fields | N/A | No entry field |
| Numeric right alignment | N/A | No entry control, list or table |
| Navigation behaviour unchanged | Pass | `navigation.spec.ts` (37 tests) |
| No pure black or white in dark theme | Pass | Style-guide dashboard states, Dark |
| Both themes verified (screenshots) | Pass | Dashboard baselines regenerated; net rise (Light 1440) and fall (Dark 1024) checked by eye |
| WCAG 2.2 AA and contrast | Pass | Style-guide dashboard states, both themes, after fixing an invalid `<dl>` and low contrast on the green tint |
| Visible focus ring | Pass | Style-guide dashboard states |
| Status not by colour alone | Pass | Icon, sign and hidden direction word (component tests) |
| Lists (four §12 items) | N/A | No list or table |

On the red Total Liabilities box, a red (rise) badge's background matches the box, so it reads as
coloured text and icon rather than a chip.

## Quickstart And Quality Gates (T023)

| Check | Result |
|-------|--------|
| `dotnet build` | Pass: 0 warnings |
| `dotnet test --filter` Dashboard classes (SQL Server included, with `DashboardMetrics` and `asOf` tests) | Pass: 57 tests |
| `dotnet list package --vulnerable --include-transitive` | Pass: none |
| `npm run typecheck`, `npm run lint` | Pass |
| `npm run test` | Pass: 2189 tests, 91 files |
| `npm run build` | Pass; existing chunk-size warning |
| `npm audit --omit=dev` | Pass: 0 vulnerabilities |
| Style guide `-g dashboard` | Pass after the FR-016 change (fit test rerun); screenshot run: 56 tests |
| `navigation.spec.ts` | Pass: 37 tests |
| Integration `dashboard.spec.ts` | Pass |

Not run: whole `dotnet test` and whole browser suites (test cadence in the `clutch-*` skills), so
quickstart's unfiltered `dotnet test` was replaced by the filtered run.

## Rerun After UI Changes

User changes after completion: information buttons, subtitle and "As at" removed; month under each
amount; boxes laid out as the Cash at Bank boxes. These results replace the frontend rows above.

| Check | Result |
|-------|--------|
| `npm run typecheck`, `npm run lint`, `npm run build` | Pass |
| `npm run test` | Pass: 2187 tests, 91 files |
| Dashboard tests after the final wrap fix | Pass: 83 tests |
| Style guide `-g dashboard`, with screenshots | Pass: 64 tests |
| Integration `dashboard.spec.ts` | Pass: 1 test (rerun by T024 once port 7180 was free) |
| .NET checks | Not rerun: no C# changed |

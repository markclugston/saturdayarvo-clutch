# Validation: 065 Balance Sheet Row Links

## T022 Security review (SEC-001, SEC-003)

Reviewed by the implementing session against the full diff, not by a separate reviewer.

- The endpoint is unchanged apart from one additive field. The ids come from the owner-scoped rows `MonthEndData.ReadAsync(ownerUserId, …)` already supplied; no new query. `Only_the_callers_accounts_and_assets_appear` now also asserts another user's account and asset ids never appear. PASS
- The opened screens keep their own ownership checks (`/api/assets/{id}/edits`, `/api/accounts/{id}`); the id is a handle, not a grant. PASS
- Logs are unchanged and stay counts-only; `BalanceSheetLoggingTests` pass. PASS
- The web schema validates `id` as a UUID and ties `null` to Savings, so a malformed id never reaches a route (`assetPath`). PASS
- No `dangerouslySetInnerHTML`, no new package, no secrets. PASS
- `npm audit --omit=dev`: 0 vulnerabilities. `dotnet list package --vulnerable --include-transitive`: the same moderate transitive advisory as 064 (GHSA-47j5-f64q-w7xc, `Microsoft.AspNetCore.Identity.EntityFrameworkCore` and `Microsoft.Extensions.Identity.Core` 10.0.14, test project). This feature adds no package. Reported, not changed.

## T023 UI compliance (WEB-001), Light and Dark

| Item | Result |
|---|---|
| Only tokens used | PASS: `npm run lint` clean (`group cursor-pointer` on the row, `group-hover:bg-hover` on its cells with `rounded-l-control`/`rounded-r-control` at the ends, `focus-visible:focus-ring` and `rounded-control` on the button) |
| No borders or dividers on containers | PASS: rows keep the `hairline-b` of `ListRow` |
| Transitions and motion | PASS: none added |
| Surface hierarchy | PASS: unchanged |
| Built from primitives | PASS: `ListRow`/`ListCell`; the name control is a plain `button` with token classes, as the plan records |
| Floating labels, formatted fields | N/A: no entry fields |
| Title Case | PASS: no new labels; button text is the asset or account name |
| Right-aligned numbers | PASS: amount and share cells unchanged |
| Navigation behaviour | PASS: unchanged; `App.test.tsx` covers current states |
| Dark theme colours | PASS: style-guide states `balance-sheet-row-hover` and `balance-sheet-row-focus` run in both themes |
| Both themes verified | PASS: style-guide states, 24 tests |
| Axe and contrast | PASS: `balance-sheet.spec.ts` axe in Light and Dark with clickable rows |
| Focus ring | PASS: `balance-sheet-row-focus` asserts a visible outline on the keyboard-focused button |
| Status not by colour alone | PASS: no status added |
| Lists match §12 | PASS apart from the approved differences |
| Lists: pinned scroll, edit/remove, states | N/A or unchanged: a 6-row list with no actions column |
| Differences approved | PASS: clickable row recorded in plan and `references/lists.md` (T019), approved 2026-12-10 |
| FR-007 / SC-003 | PASS: figures, order and layout unchanged; Savings and Other have no button, pointer or tint (component and browser tests) |

## T024 Quality gates (quickstart.md commands only)

| Gate | Result |
|---|---|
| `dotnet build saturdayarvo-clutch.slnx` | PASS, 0 warnings, 0 errors |
| `dotnet test tests/Clutch.API.Tests --filter "FullyQualifiedName~BalanceSheet"` (Docker up) | PASS, 36 of 36 |
| `dotnet list … package --vulnerable --include-transitive` | One pre-existing moderate transitive advisory, see T022 |
| `npm run lint` | PASS |
| `npm run typecheck` | PASS |
| `npx vitest run src/features/balance-sheet src/App src/lib/api` | PASS, 234 of 234 |
| `npx playwright test e2e/balance-sheet.spec.ts` | PASS, 19 of 19 |
| style-guide e2e filtered to `balance-sheet` | PASS, 24 of 24 |
| `npm run build` | PASS |
| `npm audit --omit=dev` | PASS, 0 vulnerabilities |

## T025 Independent security review (Phase 7: Convergence, SEC-001)

Replaces the self-review in T022. Run by a separate read-only reviewer agent that did not write the code, over the full working-tree diff, following the `clutch-security-review` independent review procedure. No findings.

| Check | Result |
|---|---|
| OWASP Top 10 | PASS: ids come only from owner-filtered rows (`BalanceSheetEndpoints.cs` takes the owner from the claim; `MonthEndData.ReadAsync` filters accounts and assets by `OwnerUserId == ownerUserId`, lines 26 and 50); no SQL, `dangerouslySetInnerHTML`, `eval` or `href` added |
| AuthN / AuthZ | PASS: `/api/balance-sheet` requires authorization; the opened screens' endpoints (`/api/assets/...`, `GET /api/accounts/{accountId:guid}`) match on id and owner and return not found otherwise, so the id is a handle, not a grant |
| Input validation | PASS: client schema `uuid().nullable()` with the savings ⇔ null refine; `assetPath` encodes the id with `encodeURIComponent` (`assetRoute.ts:30`); server routes use `guid` constraints |
| Secrets | PASS: none added |
| Sensitive data | PASS: service logs stay counts and status only; no ids, names or amounts in logs or errors |
| Dependencies | PASS: no package, lock or project file changed |
| Third-party UI code | PASS: none added |

Vulnerabilities outside the diff: none seen. The two key claims (owner filter, path encoding) were re-checked in the code after the review.

## T026 Second currency in the browser test (Phase 7: Convergence)

`e2e/balance-sheet.spec.ts` "opens the asset and account lines of a second currency": with an AUD and a JPY sheet, the JPY Gold row opens `/assets/{id}` with Assets current, Back returns to the Balance Sheet, the JPY Yen Card row opens the account with Accounts current, and the JPY Savings row has no button.

| Gate | Result |
|---|---|
| `npx playwright test e2e/balance-sheet.spec.ts` | PASS, 20 of 20 |
| `npx eslint e2e/balance-sheet.spec.ts` | PASS |
| `npm run typecheck`, `npx tsc --noEmit -p tsconfig.node.json` | PASS |

## T027 Validation record (Phase 7: Convergence)

T023's token row corrected to the classes `BalanceLinesCard.tsx` uses: the hover tint is `group-hover:bg-hover` on the cells, not `hover:bg-hover` on the row.

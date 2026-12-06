# Validation: Expense Descriptions

## Quality gates (quickstart.md)

| Gate | Result |
|---|---|
| `dotnet build -c Release` | 0 warnings, 0 errors (Debug build blocked only by a debugger holding `Clutch.API.dll`, not by code) |
| `dotnet test -c Release --filter Assets\|DeleteAccount\|Parity\|Migration` | 518 tests; the one failure (a test reading stored rules while its own edit was active) was fixed and `AssetUpdateTests` re-run: 45 passed |
| Web `npm run lint`, `npm run typecheck` | Pass |
| Web `npm test` | 98 files, 2442 tests pass |
| Web `npm run build` | Pass |
| `npm audit --omit=dev` | 0 vulnerabilities |
| `playwright test e2e/assets.spec.ts` | 20 passed (quickstart Browser scenarios 1–7, incl. keyboard order through the expense tag field and tooltip) |
| `test:e2e:style-guide -g asset-cash-flow-rules` | 8 passed (axe, focus, both themes, two desktop widths) with expense descriptions |

## Reviews

- **AUD-001**: only new `Audit` rows are added (`AssetUpdate` text gains expense clauses); no Audit row is updated or deleted. Account delete text is unchanged.
- **DOT-002 query review**: both asset loads that feed a save or edit lease use `Include(ExpenseAccounts).ThenInclude(Descriptions)` with `AsSplitQuery`. The list replace writes children through the aggregate; the delete query reads valuations only and the delete audit snapshot omits account lists. Cascade `Accounts → AssetExpenseAccounts → AssetExpenseAccountDescriptions` is covered by `DeleteAccountTests` and the migration test.
- **OPS-001 migration review**: `AssetExpenseAccountDescriptions` Up creates the table, FK (CASCADE) and two unique indexes (`DescriptionKey` with `Latin1_General_100_BIN2`, `Position`). No data copied. Down drops the table and loses every expense description (stated in the migration summary). Up/Down/Up proven on a database with an existing expense entry.
- **Security (SEC-001/003/004)**: ownership checks unchanged and per entry; the list over 5 is refused before per-item checks; the financial-identifier rule and messages are shared with income and never echo the text; logging test confirms expense descriptions never appear in logs and refusals are measured `invalid`. Browser and server rules share `assetCashFlowRuleSamples.json`.
- **ARC-001**: diff is limited to FR-001–FR-009; no transaction matching.

## UI compliance (WEB-001)

The expense field is the income `AccountDescriptions` component rendered with expense wording, so every shared primitive (`TagField`, `Tooltip`, `ErrorMessage`) and Title Case label is the one already reviewed for income. Verified by the style-guide run above in Light and Dark, keyboard reachability by the narrow-screen test, and lint (`clutch/style-tokens`) with no findings. No new list or table.

# Clutch Code Index

The source code is the only source of truth. This file holds no facts, only where to look, so
it doesn't need updating when code changes. If a pointer is missing, or the file no longer
contains what's described, search for the concern and update the pointer.

**Convention by example:** before adding a file, open its nearest sibling in the same area
(same folder, or the same layer in another area) and follow its pattern. Don't invent structure.
Exception: every list follows the list standard below, whatever its siblings do.

| To find… | Read |
|---|---|
| Projects in the solution | the `.slnx` file at the repository root |
| .NET stack, package versions, build settings | `src/Clutch.API/Clutch.API.csproj`, `tests/Clutch.API.Tests/Clutch.API.Tests.csproj` |
| Frontend stack, versions and npm scripts (build, lint, typecheck, test, e2e) | `src/clutch-web/package.json` |
| Service registration, middleware, health endpoints, OpenTelemetry meters | `src/Clutch.API/Program.cs` |
| What exported logs and traces may carry (redaction) | `src/Clutch.API/Infrastructure/Telemetry/` |
| Which meters are exported; the check that every metric has a description | `src/Clutch.API/Application/TelemetryMeters.cs`; `tests/Clutch.API.Tests/Unit/Telemetry/MetricDescriptionTests.cs` |
| EF Core, Identity, auth cookies | `src/Clutch.API/Infrastructure/DependencyInjection.cs` |
| Sign-in, session and CSRF endpoints | `src/Clutch.API/Api/Security/` |
| Names that must differ by more than letter case (categories, CSV file configurations, assets) | `src/Clutch.API/Domain/Shared/NameKey.cs`; `src/clutch-web/src/lib/nameKey.ts`; the pinned capitals both use, `src/clutch-web/src/lib/nameKeyCapitals.json` |
| Sign-in and registration rate limits; request body size limits per endpoint | `src/Clutch.API/Api/Security/SecurityRateLimits.cs`; `src/Clutch.API/Api/Endpoints/RequestBodyLimit.cs` |
| Error responses (ProblemDetails) | `src/Clutch.API/Api/ProblemDetails/` |
| Request bodies and query values read one by one, so a wrong-typed one names its field | `src/Clutch.API/Api/Endpoints/JsonBody.cs`, `QueryValue.cs` |
| Import file content rules, on the server and in the browser | `src/Clutch.API/Infrastructure/Imports/CsvImportParser.cs`; `src/clutch-web/src/features/imports/importContentValidation.ts`, `parseCsv.ts` |
| Import date formats and how a value is read; date and number format detection | `src/Clutch.API/Application/Imports/ImportDateFormat.cs`; `src/clutch-web/src/features/imports/importDateFormats.ts`, `importNumberFormat.ts`; shared samples `src/clutch-web/src/test/importDateSamples.json` |
| Samples that hold a browser validation rule to its server copy | `src/clutch-web/src/test/*Samples.json`, read by .NET tests through `tests/Clutch.API.Tests/ParitySamples.cs` |
| Endpoint pattern | any file in `src/Clutch.API/Api/Endpoints/` |
| Use cases, metrics per area | `src/Clutch.API/Application/<Area>/` (e.g. `src/Clutch.API/Application/Imports/ImportMetrics.cs`) |
| Account delete: what goes with it, lock order, audit entry; the button and its confirmation | `src/Clutch.API/Application/Accounts/AccountService.cs` (`DeleteAsync`); `src/clutch-web/src/features/accounts/DeleteAccountControl.tsx` |
| Sign-in and registration validation, on the server and in the browser; the sign-in page and startup dialog | `src/Clutch.API/Application/Security/`; `src/clutch-web/src/features/auth/` |
| Assets: list, edit with its lease, valuations, cash flow rules | `src/Clutch.API/Application/Assets/AssetService.cs`, `AssetEditService.cs`, `AssetLeaseStore.cs`; `src/Clutch.API/Domain/Assets/`; `src/clutch-web/src/features/assets/` |
| Available balances per account | `src/Clutch.API/Application/AvailableBalances/AvailableBalanceService.cs`; `src/Clutch.API/Api/Endpoints/AvailableBalanceEndpoints.cs` |
| Category tree: nodes, names, add and delete; the Categories page | `src/Clutch.API/Domain/Categories/CategoryNode.cs`, `CategoryNameValidator.cs`; `src/Clutch.API/Application/Categories/CategoryNodeService.cs`; `src/Clutch.API/Api/Endpoints/CategoryNodeEndpoints.cs`; `src/clutch-web/src/features/categories/` |
| Budget: category budgets, allocations, review, live events; the Budget page, category tree and picker | `src/Clutch.API/Domain/Budget/`; `src/Clutch.API/Application/Budget/` (`CategoryBudgetService.cs`, `AllocationService.cs`, `BudgetReviewService.cs`, `BudgetEventsHub.cs`); `src/Clutch.API/Api/Endpoints/BudgetReviewEndpoints.cs`, `BudgetEventStream.cs`; `src/clutch-web/src/features/budget/` (`BudgetPage.tsx`, `budgetTree.ts`, `CategoryPicker.tsx`) |
| Automatic categorisation: pipeline, certainty and confidence, merchant rules, ML training, relearn | `src/Clutch.API/Domain/Categorisation/`; `src/Clutch.API/Application/Categorisation/` (`CategorisationRunner.cs`, `RelearnService.cs`, `ModelTrainer.cs`); `src/Clutch.API/Infrastructure/Categorisation/`; UI `src/clutch-web/src/features/budget/RelearnControl.tsx`, `AllocationConfidence.tsx` |
| Transactions: read and delete | `src/Clutch.API/Domain/Transactions/Transaction.cs`; `src/Clutch.API/Application/Transactions/TransactionService.cs`; `src/Clutch.API/Api/Endpoints/TransactionEndpoints.cs` |
| User preferences (theme, navigation, payoff timeline view) | `src/Clutch.API/Application/Preferences/`; `src/Clutch.API/Domain/Preferences/`; `src/Clutch.API/Api/Endpoints/ThemePreferenceEndpoints.cs`, `NavigationPreferenceEndpoints.cs`, `LoanPayoffTimelinePreferenceEndpoints.cs`; `src/clutch-web/src/features/preferences/` |
| Admin import limits page | `src/Clutch.API/Api/Endpoints/AdminImportLimitEndpoints.cs`; `src/clutch-web/src/features/admin/` |
| Domain model, account ownership, audit events | `src/Clutch.API/Domain/<Area>/`, `src/Clutch.API/Domain/Audit/` |
| CSV file configurations: listing, deleting, saving with a review, remembering at confirm | `src/Clutch.API/Application/Imports/CsvFileConfigurationService.cs`, `ImportReviewService.cs`, `ConfirmImportService.cs`; `src/Clutch.API/Domain/Imports/CsvFileConfiguration.cs`; UI in `src/clutch-web/src/features/imports/ImportPage.tsx` (panel `ImportMappingForm.tsx`, rules `csvFileConfigurationValidation.ts`) |
| Database model and migrations | `src/Clutch.API/Infrastructure/Persistence/` |
| Unit test pattern | a sibling in `tests/Clutch.API.Tests/Unit/<Area>/` |
| Integration test pattern, Docker SQL Server fixture and its test trait | `tests/Clutch.API.Tests/Integration/Accounts/SqlServerFixture.cs` and a sibling test in the same area |
| API client, CSRF handling, response schemas | `src/clutch-web/src/lib/api/` |
| Frontend feature pattern (components, `api.ts`, hooks, tests) | a sibling folder in `src/clutch-web/src/features/` |
| UI primitives and their variants (`class-variance-authority`), class merging (`cn`) | `src/clutch-web/src/components/ui/`, `src/clutch-web/src/lib/utils.ts` |
| Theme runtime and tokens (colours, radii, shadow, font, focus ring, hairlines, reduced motion) | `src/clutch-web/src/components/theme/`, `src/clutch-web/src/index.css` |
| Lint configuration (typescript-eslint rules applied) | `src/clutch-web/eslint.config.js` |
| Compiler strictness | `src/clutch-web/tsconfig.app.json`, `tsconfig.node.json` |
| Style lint rule (`clutch/style-tokens`) and its tests | `src/clutch-web/eslint-rules/clutch-style.js`, `clutch-style.test.js` |
| Numeric right-alignment lint rule (`clutch/numeric-align`) and its tests | `src/clutch-web/eslint-rules/clutch-numeric-align.js`, `clutch-numeric-align.test.js` |
| Render error boundaries (whole app and page content); console handling of render errors | `src/clutch-web/src/components/error-boundary/` |
| Percentage, currency and whole-number entry fields; display formatting of amounts | `src/clutch-web/src/features/mortgages/FormattedNumberField.tsx`; `src/clutch-web/src/lib/formatCurrencyAmount.ts` |
| List standard: shared list parts and delete confirmation, and the reference list | `src/clutch-web/src/components/ui/list.tsx`, `delete-dialog.tsx`; `src/clutch-web/src/features/assets/AssetsPage.tsx`; rules in `clutch-ui-style` §12 |
| List card stopped at the top of the content panel while the page scroll moves its rows, with the column header held | `src/clutch-web/src/lib/usePinnedList.ts` |
| Mortgage details on an account (columns, version, rate changes, save, list of complete accounts) | `src/Clutch.API/Domain/Accounts/Account.cs`; `src/Clutch.API/Application/Mortgages/MortgageService.cs`; `src/Clutch.API/Api/Endpoints/MortgageEndpoints.cs` |
| Mortgage Details group on the account screen (load, save) and the Mortgages tab cards | `src/clutch-web/src/features/mortgages/AccountMortgageDetails.tsx`, `LoanDetailsForm.tsx`; `MortgagesPage.tsx` |
| Mortgage Actual Balance values shared by the schedule column and the Burndown chart | `src/clutch-web/src/features/mortgages/actualBalances.ts` |
| Mortgage Forecast Balance calculation (median recent payment and each period's interest) | `src/clutch-web/src/features/mortgages/forecastBalances.ts` |
| Mortgage Payoff Summary (payoff dates, interest and time saved, behind schedule) and its text | `src/clutch-web/src/features/mortgages/payoffSummary.ts` |
| Burndown card: information boxes, balance chart with callouts, payoff timeline, callout placement | `src/clutch-web/src/features/mortgages/LoanPayoffTimeline.tsx`; `PayoffBoxes.tsx`, `BurnDownChart.tsx`, `PayoffTimeline.tsx`, `chartGeometry.ts` |
| Dashboard Cash At Bank Delta and balance line: month-end and delta calculation, endpoint, charts, shared axis (`chartAxis.ts`), plot height to fill the screen (`usePlotHeight.ts`), charts (`CashAtBankDeltaChart.tsx`, `CashAtBankBalanceChart.tsx`) and the line chart's hover panel | `src/Clutch.API/Domain/Dashboard/CashAtBankDelta.cs`, `src/Clutch.API/Application/Dashboard/`, `src/Clutch.API/Api/Endpoints/DashboardEndpoints.cs`; `src/clutch-web/src/features/dashboard/` |
| Dashboard Properties tab: asset cards (`GET /api/dashboard/properties`), asset net position calculation, month-end series, shared change badge | `src/Clutch.API/Domain/Dashboard/AssetNetPosition.cs`, `NetPosition.cs` and `MonthEndSeries.cs` (Balance Sheet); `src/Clutch.API/Application/Dashboard/PropertiesService.cs`; `src/clutch-web/src/features/dashboard/PropertiesTab.tsx`, `AssetCard.tsx`, `netPositionChange.ts`, `ChangeBadge.tsx` |
| Balance Sheet page: month-end asset and liability lines, trend and allocation; the owner-scoped month-end reads and `asOf` rule it shares with the Dashboard; the shared total boxes | `src/Clutch.API/Domain/Dashboard/BalanceSheet.cs`, `src/Clutch.API/Application/Dashboard/BalanceSheetService.cs`, `MonthEndData.cs`, `AsOfDate.cs`, `src/Clutch.API/Api/Endpoints/BalanceSheetEndpoints.cs`; `src/clutch-web/src/features/balance-sheet/` (`BalanceSheetPage.tsx`, `BalanceLinesCard.tsx`, `NetPositionTrendChart.tsx`, `AssetAllocationCard.tsx`); `src/clutch-web/src/features/dashboard/PositionBoxes.tsx` |
| Dashboard asset card: header and badge, cash invested, better off by, ownership bar, chart and information icons; derivation and whole-unit amounts | `src/clutch-web/src/features/dashboard/AssetCard.tsx`, `assetCardFigures.ts`, `AssetNetPositionChart.tsx`, `InfoTip.tsx` |
| Card (group) primitives: surface and padding, standard header (title, subtitle, top-right controls); lint check against hand-built cards | `src/clutch-web/src/components/ui/card.tsx` (`Card`, `CardHeader`); `handBuiltCard` in `src/clutch-web/eslint-rules/clutch-style.js` |
| Dashboard card "As of" subtitle (last day of the month), card subtitle primitive | `src/clutch-web/src/features/dashboard/monthText.ts` (`asOfText`); `CardDescription` in `src/clutch-web/src/components/ui/card.tsx` |
| Style-guide browser states (axe, focus, surfaces, screenshots) | `src/clutch-web/e2e/style-guide.spec.ts`, `playwright.style-guide.config.ts` |
| Component test helpers | `src/clutch-web/src/test/` |
| Browser test setup: mocked-API config, real-API config and its user provisioning | `src/clutch-web/playwright.config.ts`, `playwright.integration.config.ts`, `src/clutch-web/e2e/integration-setup.ts`, `src/clutch-web/e2e/fixtures.ts` |
| CI build and test workflow; the script that writes its per-test run summary | `.github/workflows/ci.yml`; `.github/scripts/test-summary.mjs` |
| Which checks a change needs (affected-tests selector), the specs and test folders covering each area, the pre-commit hook that requires a verified run | `scripts/affected-tests.mjs`; `scripts/affected-tests.json`; `.githooks/pre-commit` |
| Time, test counts and token cost of every test run, per suite and per prompt (append-only, hash-chained); the Claude Code hooks that tag runs with their prompt | `scripts/test-metrics.mjs`; `.claude/settings.json` |
| Whether a task ticked `[X]` in a feature's tasks.md has the test files it names (run by the selector when a tasks.md changes) | `.specify/tools/check-task-evidence.mjs` |
| Whether this index's paths exist and every area has an entry (run by the selector when the index changes or a file is added or removed) | `.specify/tools/check-code-index.mjs` |
| Mechanical checks of spec, plan and tasks: affected code paths, Constitution Check IDs, requirement coverage, task format (run by the selector, `-Stage auto`, when a spec or plan changes) | `.specify/tools/check-spec-artifacts.ps1` |
| Local run and debug setup | `.vscode/launch.json`, `README.md` |

**Settled decisions:** a behaviour already implemented in the code (auth, ownership, error
format, audit storage, telemetry, data fetching and validation) is settled. Specify, clarify and
plan record it as an assumption, citing the file above, and never raise it as NEEDS
CLARIFICATION. Only a feature that changes it should discuss it.

**Defaults when the feature description is silent** (also settled):

- Concurrent edits: the version check in `src/Clutch.API/Application/Mortgages/MortgageService.cs`. Add edit leases only when the description asks for them.
- Performance, scale and observability: the constitution's requirements, with no added targets or mechanisms.
- Lists: style and behaviour follow the list standard (`clutch-ui-style` §12). Differ only where the user explicitly asks or approves.

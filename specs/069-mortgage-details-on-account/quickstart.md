# Quickstart: Mortgage Details On The Account Screen

Relevant checks only (whole-project runs are not required). SQL Server integration tests need Docker (`tests/Clutch.API.Tests/Integration/Accounts/SqlServerFixture.cs`).

From the repository root:

```powershell
dotnet build saturdayarvo-clutch.slnx
```

```powershell
dotnet test tests/Clutch.API.Tests --filter "FullyQualifiedName~Mortgage|FullyQualifiedName~AccountDelete|FullyQualifiedName~MetricDescription"
```

```powershell
.\.specify\tools\test-seed-data.ps1
```

From `src/clutch-web`:

```powershell
npm run lint
```

```powershell
npm run typecheck
```

```powershell
npx vitest run src/lib/api src/features/mortgages src/features/accounts src/features/dashboard
```

```powershell
npx playwright test e2e/mortgages.spec.ts
```

```powershell
npx playwright test --config playwright.style-guide.config.ts
```

```powershell
npx playwright test --config playwright.integration.config.ts e2e/mortgages.spec.ts
```

## Expected outcomes

| Scenario | Spec | Proven by |
|---|---|---|
| Group sits between the description group and the transactions row, with no Name or Mortgage Account | US1 1–2, FR-003, FR-005 | Account screen component test; e2e |
| Save, reload, Interest Rates dialog work on the account | US1 3–5, FR-004 | Component tests; API integration tests (`PUT`/`GET` account mortgage) |
| Mortgages tab: no tabs or form; one titled card per complete account, ordered by name; empty state | US2 1–5, FR-001, FR-002, FR-002a, FR-002c | `MortgagesPage` component tests; `GET /api/mortgages` integration test |
| Burndown charts keep their standard size; Schedule view pushes cards down | US2 6, 8, FR-002b | e2e with two cards |
| One view for all cards | US2 7 | Component test |
| Data move keeps the earliest mortgage per account, discards the rest, audits each discard | US3, FR-007, SC-001 | Migration integration test on SQL Server |
| Owner only; foreign account is 404 | FR-008 | Integration tests |
| Save audited; version conflict 409 | FR-009, edge cases | Integration tests |
| Account delete removes details and rate changes | Edge case | Account delete integration test |
| Same server and browser validation without Name and Account | SEC-004 | Validator unit tests; `loanDraft` tests |

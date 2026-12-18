# Implementation Plan: Close Validation Gaps

**Branch**: `038-close-validation-gaps` | **Date**: 2026-11-30 | **Spec**: [spec.md](spec.md)

## Summary

Brings every listed field up to SEC-004: the same rule in the browser (error on the field, nothing sent) and on the server (error keyed to the field, saying why). Server work: distinct account description messages, per-rule registration errors, a signed-in read of the maximum file size, and one shared JSON body reader that names wrong-typed fields on the listed endpoints. Browser work: shared validation modules for account description, category name and registration, plus a file-size check on the import page. No schema change.

## Technical Context

**Baseline**: The existing stack and settled decisions in the code (see `.specify/docs/code-index.md`).

**Feature-specific changes**:
- No new packages, no migration, no new audit events.
- **Shared JSON body reader** (new, `Api/Endpoints/JsonBody.cs`): generalises `ReadPropertiesAsync` from `AdminImportLimitEndpoints.cs` (which then uses it, unchanged in behaviour). Reads at most the endpoint's declared body limit, parses one JSON object, and gives typed reads (text, number, whole number, true/false, list, object) that record the field path of each wrong-typed or unrepresentable value. Missing or `null` stays absent, so required-field rules remain with the existing validators. Malformed JSON, a non-object root, or invalid text → generic 400 naming no field. Wrong types → 400 naming every such field; domain validation runs only when there are none. Shapes in `contracts/validation-errors.md`.
- **Endpoints switched from bound records to the reader**: mortgages (POST, PUT), assets (POST, PUT), available balances (POST), accounts (POST, PATCH), category nodes (POST, PATCH), security register and login. Request records stay only as `.Accepts<T>("application/json")` OpenAPI metadata. Asset and mortgage `ToDecimal` (sign-keeping overflow) is replaced by the reader's number read, which names `1e400` as unrepresentable (spec edge case). Login maps any wrong type to its existing non-specific 401 (FR-009).
- **Account description** (`Domain/Accounts/AccountDescriptionValidator.cs`): adds `Validate(string?)` returning blank, too long, contains identifier, or none; `IsValid` delegates to it. `AccountService` maps each to its own `description` message on create and update (FR-004).
- **Registration** (`Api/Security/SecurityEndpoints.cs` plus new `Application/Security/RegistrationValidator.cs`): checks email and each password rule, reading the rules from `IdentityOptions` so the configuration in `Infrastructure/DependencyInjection.cs` stays the one source. Runs before `UserManager.CreateAsync`, so an existing email is only reached with a valid password and then gets today's generic result (FR-008, SC-005).
- **Maximum file size** (`Api/Endpoints/ImportEndpoints.cs`): new `GET /api/import-limits/file-size` for any signed-in user (FR-010). The admin endpoint is unchanged.
- **Browser**:
  - `containsFinancialIdentifier` moves from `features/imports/csvFileConfigurationValidation.ts` to `src/lib/financialIdentifier.ts` and is shared.
  - New `features/accounts/accountDescriptionValidation.ts` is used by `AccountsPage.tsx` (which also checks currency and stops clearing the description on a server error, FR-003) and `AccountDetailsForm.tsx`.
  - New `features/categories/categoryNameValidation.ts` is used by `AddCategoryForm.tsx` and the rename editor in `CategoriesPage.tsx`, with server `name` errors on the field.
  - New `features/auth/registrationValidation.ts` is used by `AuthPage.tsx`, for registration only.
  - `ImportPage.tsx` checks the chosen file against the limit fetched on page load and skips the check if the fetch fails.
  - Field-error presentation follows `AccountDetailsForm.tsx` and `ImportLimitsPage.tsx`.
- Browser and server rule parity is tested on shared inputs on both sides: identifier samples, Identity character classes and `EmailAddressAttribute` behaviour.

**Performance Goals**: Constitution defaults. Browser checks are synchronous; the file-size read is one small GET per import page load.

**Constraints**: No message names types, framework or paths (FR-014). Registration responses must not distinguish existing emails. Sign-in stays non-specific.

**Scale/Scope**: About 12 API files and 10 web files, plus their tests.

## Constitution Check

| ID | Applies | How the plan complies | Gate / evidence | Status |
|----|---------|-----------------------|-----------------|--------|
| ARC-001 | Yes | Only the five listed gaps; rules stay in domain and validators, and endpoints only read bodies. | Review | Pass |
| DOT-001 | Yes | .NET 10, no new packages; build and all tests pass. | Build, tests | Pending |
| ENG-001 | Yes | One unit or integration test per server rule and per wrong-typed endpoint, one component test per UI rule, and parity tests; existing suites stay green. | Test tasks, quality gates | Pending |
| SEC-001 | Yes | New read endpoint requires authorization and returns only the file size; input validation hardened at the boundary. | Independent OWASP review, dependency review | Pending |
| SEC-003 | Yes | Description identifier rule enforced in both places; errors never echo submitted values; registration does not disclose existing emails. | Security review | Pending |
| SEC-004 | Yes | Every listed field and rule enforced in UI and server with per-field reasons; no implementation details in messages (`contracts/validation-errors.md`). | Validation tests in UI and server, security review | Pending |
| WEB-001 | Yes | Title Case labels unchanged; field errors use the existing `FloatingField` error and focus pattern; WCAG 2.2 AA (`aria-invalid`, described-by, focus on first failing field). | Frontend gates, UI compliance checklist | Pending |
| Perf & Observability | Yes | Feedback is immediate in the browser; no new metrics needed because no new operation is added. | 500 ms feedback | Pending |

N/A: DOT-002 (no new queries or schema), AUD-001 (no audit change), OPS-001 (no migration or new service), SEC-002 (no secrets).

WEB-001 style guide sections: §4 Form controls, §5 Components (error message), §7 Typography (Title Case), §9 Accessibility. Gate: every item in `clutch-ui-style/references/compliance-checklist.md`. No list is added or changed.

## Project Structure

### Documentation (this feature)

```text
specs/038-close-validation-gaps/
├── plan.md
├── quickstart.md
├── contracts/validation-errors.md
└── tasks.md
```

No `research.md` (no open unknowns) and no `data-model.md` (no entity or schema change).

### Source Code (files this feature touches)

```text
src/Clutch.API/Api/Endpoints/JsonBody.cs                      (new)
src/Clutch.API/Api/Endpoints/AdminImportLimitEndpoints.cs
src/Clutch.API/Api/Endpoints/AccountEndpoints.cs
src/Clutch.API/Api/Endpoints/AssetEndpoints.cs
src/Clutch.API/Api/Endpoints/AvailableBalanceEndpoints.cs
src/Clutch.API/Api/Endpoints/CategoryNodeEndpoints.cs
src/Clutch.API/Api/Endpoints/MortgageEndpoints.cs
src/Clutch.API/Api/Endpoints/ImportEndpoints.cs
src/Clutch.API/Api/Security/SecurityEndpoints.cs
src/Clutch.API/Application/Security/RegistrationValidator.cs  (new)
src/Clutch.API/Application/Accounts/AccountService.cs
src/Clutch.API/Domain/Accounts/AccountDescriptionValidator.cs

tests/Clutch.API.Tests/Unit/Accounts/          (description reasons, parity samples)
tests/Clutch.API.Tests/Unit/Security/          (registration rules)
tests/Clutch.API.Tests/Unit/Api/               (JsonBody reader)
tests/Clutch.API.Tests/Integration/{Accounts,Assets,Categories,Mortgages,Security,Imports}/

src/clutch-web/src/lib/financialIdentifier.ts(.test.ts)                  (new; moved)
src/clutch-web/src/lib/api/schemas.ts
src/clutch-web/src/features/imports/csvFileConfigurationValidation.ts
src/clutch-web/src/features/imports/api.ts, ImportPage.tsx(.test.tsx)
src/clutch-web/src/features/accounts/accountDescriptionValidation.ts(.test.ts) (new)
src/clutch-web/src/features/accounts/AccountsPage.tsx(.test.tsx), AccountDetailsForm.tsx(.test.tsx)
src/clutch-web/src/features/categories/categoryNameValidation.ts(.test.ts)    (new)
src/clutch-web/src/features/categories/AddCategoryForm.tsx, CategoriesPage.tsx(.test.tsx)
src/clutch-web/src/features/auth/registrationValidation.ts(.test.ts)          (new)
src/clutch-web/src/features/auth/AuthPage.tsx(.test.tsx)
```

**Structure Decision**: Existing layout, following sibling files. The identifier check moves to `src/lib/` because two features now use it.

## Complexity Tracking

None.

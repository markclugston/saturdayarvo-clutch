# Implementation Plan: Close Open Gaps

**Branch**: `040-close-open-gaps` | **Date**: 2026-11-30 | **Spec**: [spec.md](spec.md)

## Summary

Registration says when an address already has an account; the category name rule (and its storage key) extends to mortgages and CSV file configurations; two refusals name the target id. Built on the uncommitted feature 039.

## Technical Context

**Baseline**: The existing stack and settled decisions in the code (see `.specify/docs/code-index.md`).

**Feature-specific changes**:
- **Sign-up**: `POST /api/security/register` looks the address up once its format is valid, adds an `email` error beside any password errors, and answers a duplicate found at save the same way (`contracts/validation-errors.md`). The browser shows it through the existing server field errors.
- **Names**: the key function moves from `CategoryNode` to `Domain/Shared/NameKey.cs`; `Mortgage` and `CsvFileConfiguration` maintain `NameKey`; one migration (`data-model.md`) moves both unique indexes to it; both services look names up by key.
- **Browser names**: the comparison moves from `categoryNameValidation.ts` to `lib/nameKey.ts`, used by categories, `loanDraft.ts` (with the other mortgages' names passed from `MortgagesPage.tsx`) and `csvFileConfigurationValidation.ts`; both name rules trim with `trimLikeServer`.
- **Target ids**: `ImportEndpoints` and `AssetProblems` add the field key beside the code.

**Performance Goals**: Constitution defaults.

**Constraints**: The `code` value of the two target refusals is unchanged, as the browser reads codes.

**Scale/Scope**: About 12 API files and 8 web files, plus their tests.

## Constitution Check

| ID | Applies | How the plan complies | Gate / evidence | Status |
|----|---------|-----------------------|-----------------|--------|
| ARC-001 | Yes | Only the four open items; the name key is domain logic. | Review | Pass |
| DOT-001 | Yes | .NET 10, no new packages. | Build, tests | Pending |
| DOT-002 | Yes | Two lookups change column; EF Core and Identity only. | Independent query review, SQL Server tests | Pending |
| AUD-001 | Yes | No audit write is added or changed. | Query review audit item | Pending |
| ENG-001 | Yes | Tests for every behaviour change. | Test tasks, quality gates | Pending |
| OPS-001 | Yes | Migration backfills and documents rollback. | Migration review | Pending |
| SEC-001 | Yes | No endpoint or access rule added; the registration rate limit stays. | Independent OWASP review, dependency review | Pending |
| SEC-003 | Yes | The duplicate message repeats no submitted value; see Complexity Tracking. | Security review | Approved exception |
| SEC-004 | Yes | Name rules, target ids and the duplicate address named; see Complexity Tracking. | Validation tests, roadmap updates | Approved exception |
| WEB-001 | Yes | Existing primitives and field-error pattern; no list changed. | Frontend gates, UI compliance checklist | Pending |
| Perf & Observability | Yes | Browser checks are immediate; existing request metrics cover registration. | 500 ms feedback | Pending |

N/A: SEC-002 (no secrets or configuration).

WEB-001 style guide sections: §4 Form controls, §5 Components, §7 Typography, §9 Accessibility. Gate: every item in `clutch-ui-style/references/compliance-checklist.md`.

## Project Structure

### Documentation (this feature)

```text
specs/040-close-open-gaps/
├── plan.md
├── data-model.md
├── quickstart.md
├── contracts/validation-errors.md
├── tasks.md
└── validation.md
```

### Source Code (files this feature touches)

```text
src/Clutch.API/Api/Security/SecurityEndpoints.cs
src/Clutch.API/Api/Endpoints/ImportEndpoints.cs, Application/Assets/AssetProblems.cs
src/Clutch.API/Domain/{Shared/NameKey,Categories/CategoryNode,Mortgages/Mortgage,Imports/CsvFileConfiguration}.cs
src/Clutch.API/Application/{Categories/CategoryNodeService,Mortgages/MortgageService,Imports/CsvFileConfigurationService}.cs
src/Clutch.API/Infrastructure/Persistence/{AppDbContext.cs,Migrations/*NameKeys*}
src/clutch-web/src/features/{auth,categories,mortgages,imports}/, lib/nameKey.ts
```

**Structure Decision**: Existing layout, following sibling files.

## Complexity Tracking

| Violation | Why Needed | Simpler Alternative Rejected Because |
|-----------|------------|-------------------------------------|
| SEC-004 (nothing OWASP guidance prohibits exposing) and SEC-003 (no disclosure in error responses): registration says an address already has an account, which OWASP's authentication guidance advises against | The user directed it on 2026-11-30: "just say the account already exists if they try to create a new account using the already registered email. this is no different to google" | A general message, and switching sign-up off, were both built or in place and the user replaced them |

**Approved exception** (2026-11-30): told of the conflict, the user said "dont change the constitution however note the exception in 040 and move on." It covers only this registration message in feature 040; the constitution is unchanged, and sign-in stays non-specific. It is not an open finding and does not block completion.

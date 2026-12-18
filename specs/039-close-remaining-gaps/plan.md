# Implementation Plan: Close Remaining Validation Gaps

**Branch**: `039-close-remaining-gaps` | **Date**: 2026-11-30 | **Spec**: [spec.md](spec.md)

## Summary

Brings the five open items up to SEC-004. The browser gains a copy of the server's CSV import rules, held to it by shared samples; sign-in, the confirm body and three query values name their failing fields; category uniqueness in storage becomes "differs only by letter case", the rule the browser and service already apply.

## Technical Context

**Baseline**: The existing stack and settled decisions in the code (see `.specify/docs/code-index.md`).

**Feature-specific changes**:
- **One migration** (`data-model.md`): `CategoryNodes.NameKey` replaces `Name` in the unique index. No new audit events (the new header rejection reuses the review-rejection audit path).
- **Package removed**: `papaparse` and `@types/papaparse`. Its delimiter detection and quoting differ from the server's reader, so the browser gets its own reader that follows the server's.
- **Browser CSV rules**:
  - `features/imports/parseCsv.ts`: records as the server's reader (CsvHelper, RFC 4180, trimming) produces them; `decodeCsv` follows the server's decoding.
  - `features/imports/importContentValidation.ts`: `CsvImportParser`'s rules in its order, returning the first failure with the server's status, message, row and field.
  - `readCsvHeaders.ts` uses the reader; `ImportPage.tsx` runs the content check inside the review request, before upload, and shows content failures from either side on the File field.
  - Currency codes and separators come from the existing currencies response.
- **Parity**: `src/test/importContentSamples.json` and `signInSamples.json`, run by both sides; a one-off differential run of generated files against the server reader is recorded in `validation.md`.
- **Server**:
  - `CsvImportParser` adds the header rules (FR-014).
  - `ImportEndpoints`: `GET /api/import-limits/file-size` becomes `GET /api/import-limits/upload` (adds the row limit, FR-001); confirm reads `JsonBody`; `reviewId` is read as text.
  - New `Api/Endpoints/QueryValue.cs` reads whole-number and id query values with `JsonBody`'s response; used for `version`, `pageSize`, `reviewId`.
  - New `Application/Security/SignInValidator.cs`, sharing the email rule with `RegistrationValidator`; login answers 400 for input failures before any account lookup.
  - `CategoryNode` maintains `NameKey`, and `CategoryNodeService` compares sibling names by it.
  - `categoryNameValidation.ts` follows the server for the characters where `toUpperCase` differs.
- **Sign-in UI**: `AuthPage.tsx` validates in both modes and no longer relies on the browser's own checks.

**Performance Goals**: Constitution defaults. The content check shows the pending button state before it reads the file.

**Constraints**: FR-004 (never refuse a file the server accepts) outranks catching more; contracts in `contracts/validation-errors.md`.

**Scale/Scope**: About 12 API files and 10 web files, plus their tests.

## Constitution Check

| ID | Applies | How the plan complies | Gate / evidence | Status |
|----|---------|-----------------------|-----------------|--------|
| ARC-001 | Yes | Only the five items and the header rule they depend on; the name key is domain logic with no persistence types. | Review | Pass |
| DOT-001 | Yes | .NET 10, no new packages; build and affected tests pass. | Build, tests | Pending |
| DOT-002 | Yes | EF Core model and migration only; no new query shape. | Independent query review, SQL Server integration tests | Pending |
| AUD-001 | Yes | The header rejection appends an audit row through the existing writer; none is updated or deleted. | Query review audit item | Pending |
| ENG-001 | Yes | Tests for every behaviour change on both sides. | Test tasks, quality gates | Pending |
| OPS-001 | Yes | Migration backfills the key and documents rollback; existing logging and metrics cover the operations. | Migration review | Pending |
| SEC-001 | Yes | The widened read endpoint still requires sign-in and returns only the two upload limits; a dependency is removed. | Independent OWASP review, dependency review | Pending |
| SEC-003 | Yes | Sign-in field errors depend only on the typed input; content failures never repeat file values. | Security review | Pending |
| SEC-004 | Yes | Each item is enforced in the browser and on the server with per-field reasons. | Parity and validation tests, security review, roadmap updates | Pending |
| WEB-001 | Yes | Existing primitives and field-error pattern; WCAG 2.2 AA. | Frontend gates, UI compliance checklist | Pending |
| Perf & Observability | Yes | Pending state shows at once; no new operation needs a metric. | 500 ms feedback | Pending |

N/A: SEC-002 (no secrets).

WEB-001 style guide sections: §4 Form controls, §5 Components (error message), §7 Typography, §9 Accessibility. Gate: every item in `clutch-ui-style/references/compliance-checklist.md`. No list is added or changed.

## Project Structure

### Documentation (this feature)

```text
specs/039-close-remaining-gaps/
├── plan.md
├── data-model.md
├── quickstart.md
├── contracts/validation-errors.md
├── tasks.md
└── validation.md          # completion evidence
```

### Source Code (files this feature touches)

```text
src/Clutch.API/Api/Endpoints/{ImportEndpoints,MortgageEndpoints,TransactionEndpoints,QueryValue}.cs
src/Clutch.API/Api/Security/SecurityEndpoints.cs
src/Clutch.API/Application/Security/{SignInValidator,RegistrationValidator}.cs
src/Clutch.API/Application/Imports/ImportReviewService.cs
src/Clutch.API/Infrastructure/Imports/CsvImportParser.cs
src/Clutch.API/Domain/Categories/CategoryNode.cs
src/Clutch.API/Infrastructure/Persistence/{AppDbContext.cs,Migrations/*CategoryNameKey*}
src/clutch-web/src/features/imports/{parseCsv,importContentValidation,readCsvHeaders,api}.ts, ImportPage.tsx
src/clutch-web/src/features/auth/{signInValidation.ts,AuthPage.tsx}
src/clutch-web/src/lib/api/schemas.ts
src/clutch-web/src/test/{importContentSamples,signInSamples,categoryNameSamples}.json
src/clutch-web/e2e/ (affected specs), package.json
```

**Structure Decision**: Existing layout, following sibling files.

## Complexity Tracking

None.

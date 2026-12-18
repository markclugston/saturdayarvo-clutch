# Implementation Plan: Format Whole-Number Fields

**Branch**: `036-format-import-limits` | **Date**: 2026-11-29 | **Spec**: [spec.md](spec.md)

## Summary

Add whole-number entry to the existing `FormattedNumberField` (a `formatWholeNumber` helper; `decimals={0}` already strips the point and fraction) and use it for the three Import Limits fields and Mortgage Duration. Import Limits keeps a string draft per field, validates each in the UI (FR-006) and maps server `errors` onto fields (FR-007). The screen stops being centred by rendering its `ContentPanel` like every other screen (FR-008). The `PUT /api/admin/import-limits` endpoint reads its body itself, as `NavigationPreferenceEndpoints.cs` does, so values too large, fractional, non-numeric or missing return a field-named 400 (FR-011). The two preference saves that read their body the same way answer undecodable text with their existing 400 instead of a 500 (FR-012).

## Technical Context

**Baseline**: See `.specify/docs/code-index.md`. Server validation, storage, auth and audit are settled and unchanged.

**Feature-specific changes**:

- `FormattedNumberField.tsx`: new exported `formatWholeNumber(raw)` (`10485760` → `10,485,760`, empty → `0`, other text shown as typed). Shape in [contracts/ui.md](contracts/ui.md).
- `ImportLimitsPage.tsx`: `LimitInput` built on `FormattedNumberField` with `decimals={0}`, `inputMode="numeric"`; draft held as strings; per-field errors from UI validation and from the server's `errors` (keys are PascalCase `nameof` names, `ImportLimits.cs`; matched case-insensitively); drops `type="number"`, `min`, `step`, `required`.
- `App.tsx`: cause of the centring is `ContentPanel wide={!showAdminSettings}`, whose non-wide inner `div` is `mx-auto max-w-5xl` (`content-panel.tsx`). Render the panel as for other screens; the section keeps `max-w-xl` (form width unchanged).
- `LoanDetailsForm.tsx`: Duration becomes a `FormattedNumberField` with `formatWholeNumber`, `decimals={0}`. `loanDraft.ts` validation unchanged (FR-010); the draft keeps plain digits, so `Number(draft.duration)` still parses.
- `AdminImportLimitEndpoints.cs` (FR-011): the PUT takes `HttpRequest` instead of binding `ImportLimitsRequest`; reads at most 1 KiB of a JSON body into a `JsonDocument`; matches property names case-insensitively; a field is read only when it is a JSON number for which `TryGetInt32` succeeds. Each unread field becomes an error under its existing key; a body that is not JSON or not an object fails all three. Read values go to the unchanged `ImportLimits.Validate()` via `ImportLimitSettingsService.UpdateAsync`, and both sets of errors go out in one `ApiProblemException` with the existing title and detail. Keeps `.Accepts<ImportLimitsRequest>` for OpenAPI. Shapes in [contracts/ui.md](contracts/ui.md#server-errors).
- `FormattedNumberField.tsx` (FR-013): swapping in the plain value on focus drops the selection the browser makes on Tab. In the focus handler, note whether the whole text is selected, put the plain value on the input at once, and reselect it only in that case. A click arrives with no full selection, so its caret placement is untouched.
- `NavigationPreferenceEndpoints.cs`, `LoanPayoffTimelinePreferenceEndpoints.cs` (FR-012): reading an undecodable name or string throws `InvalidOperationException`, not `JsonException`. Catch both around parsing only, with the body read moved outside the `try` so a fault in reading the request is not reported as invalid input. Responses and metrics are the existing ones. Shapes in [contracts/ui.md](contracts/ui.md#preference-save-errors).
- `AvailableBalanceEndpoints.cs` (FR-014): reading `balanceDate` treats undecodable text as no date, so the unchanged validator reports it. Nothing else changes.
- `LoanPayoffTimelinePreferenceEndpoints.cs` (FR-015): the body reader returns an `errors` entry for each failing field, added to the existing `400`. Undecodable text in one value fails that field; an unreadable body (including an undecodable name) fails all three. The client already ignores a failed save, so no UI change. Shapes in [contracts/ui.md](contracts/ui.md#view-save-field-errors).
- Guidance: constitution 1.10.0 already holds the rule. Update `clutch-ui-style/references/forms-components.md` §4, `clutch-frontend/SKILL.md` (table row and test rule), `.specify/docs/code-index.md` row, `assumptions.md`, then `.specify/tools/sync-agent-config.ps1 -From claude`.

**Performance Goals**: Constitution defaults.

**Constraints**: No schema or migration change; the only server changes are FR-011, FR-012, FR-014 and FR-015, and the only response change is the added `errors` (FR-015). Upper bound 2,147,483,647 (`int`, `ImportLimits.cs`).

**Scale/Scope**: 4 fields on 2 screens; 4 endpoints.

## Constitution Check

*Procedure: `clutch-constitution-check` skill.*

| ID | Applies | How the plan complies | Gate / evidence | Status |
|----|---------|-----------------------|-----------------|--------|
| ARC-001 | Yes | Only the four fields and the alignment the spec names change; UI stays in clutch-web. | Review | Pass |
| DOT-001 | Yes | Endpoint change follows the sibling body-reading pattern on .NET 10; solution builds and all tests pass. | Build, tests | Pass (planned) |
| ENG-001 | Yes | Component tests for `formatWholeNumber`, Import Limits (format, paste, errors, server field errors) and Duration; integration tests for each FR-011 case; e2e and style-guide states updated. | Test tasks, `dotnet` and `npm` gates | Pass (planned) |
| SEC-001 | Yes | Authorization unchanged; untrusted body is size-capped and parsed defensively before validation. | Independent security review | Pass (planned) |
| SEC-004 | Yes | UI validates every field (1 to 2,147,483,647, whole number); server rejects every invalid or unreadable field by name (FR-011) with fixed messages that disclose no parser or type detail. | UI and server validation tests, security review | Pass (planned) |
| SEC-003 | Yes | FR-014 handles a balance input; its error is the existing fixed message and nothing new is logged. | Tests, security review | Pass (planned) |
| WEB-001 | Yes | Whole-number rule reuses `FormattedNumberField`; fields stay right aligned via `FloatingField` numeric; Title Case labels unchanged; left edge matches other screens. | Frontend gates, UI compliance checklist | Pass (planned) |

N/A: DOT-002 (no query, schema or migration change), AUD-001 (no audit change), OPS-001 (no new logging, metric, health check or migration; FR-012 records the existing `invalid` outcome, and unhandled errors keep the existing handler), SEC-002 (no secrets), Perf & Observability (no new action; save feedback already present).

Style guide sections: §2 (layout model: content panel width and alignment), §4 (form controls: entry fields, errors), §7 and §9 (field labels, error announcement, focus). Gate: every item in `clutch-ui-style/references/compliance-checklist.md`. No list or table changes (§12 not applicable).

Post-design re-check: all applicable IDs pass as planned. SEC-004's server gap is fixed in this feature by the user's decision (2026-11-29, "Fix it in 036").

## Project Structure

### Documentation (this feature)

```text
specs/036-format-import-limits/
├── plan.md
├── quickstart.md
├── contracts/ui.md
└── tasks.md             # /speckit-tasks output
```

### Source Code (files this feature touches)

```text
src/clutch-web/src/
├── App.tsx
├── features/mortgages/
│   ├── FormattedNumberField.tsx        # + formatWholeNumber
│   ├── FormattedNumberField.test.tsx   # + whole-number cases
│   ├── LoanDetailsForm.tsx             # Duration field
│   └── LoanDetailsForm.test.tsx
└── features/admin/
    ├── ImportLimitsPage.tsx
    └── ImportLimitsPage.test.tsx
src/Clutch.API/Api/Endpoints/AdminImportLimitEndpoints.cs
src/Clutch.API/Api/Endpoints/NavigationPreferenceEndpoints.cs
src/Clutch.API/Api/Endpoints/LoanPayoffTimelinePreferenceEndpoints.cs
src/Clutch.API/Api/Endpoints/AvailableBalanceEndpoints.cs
tests/Clutch.API.Tests/Integration/Accounts/AvailableBalanceTests.cs
tests/Clutch.API.Tests/Integration/Admin/ImportLimitSettingsTests.cs
tests/Clutch.API.Tests/Integration/Preferences/NavigationPreferenceTests.cs
tests/Clutch.API.Tests/Integration/Preferences/LoanPayoffTimelinePreferenceTests.cs
src/clutch-web/e2e/
├── admin-import-limits.spec.ts
└── style-guide.spec.ts                 # import-limits states, field-error state
.claude/skills/clutch-ui-style/references/forms-components.md
.claude/skills/clutch-frontend/SKILL.md
.specify/docs/code-index.md
assumptions.md
.github/ (synced copies)
```

**Structure Decision**: Existing layout. `formatWholeNumber` sits beside `formatCurrency` because the constitution requires the same implementation.

## Complexity Tracking

None.

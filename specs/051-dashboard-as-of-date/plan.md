# Implementation Plan: Dashboard "As Of" Dates

**Branch**: `051-dashboard-as-of-date` | **Date**: 2026-12-05 | **Spec**: [spec.md](spec.md)

## Summary

Retitle the two Cash at Bank cards without "(End of Month)" and give all three Dashboard cards an "As of <last day of month>" subtitle. Frontend only: the date comes from the month each card already receives (`latest.month` for Net Position, the last chart month for Cash at Bank). A new `CardDescription` primitive carries the subtitle in the secondary text colour.

## Technical Context

**Baseline**: The existing stack and settled decisions in the code (see `.specify/docs/code-index.md`).

**Feature-specific changes**: `CardDescription` primitive in `components/ui/card.tsx`; `asOfText(month)` beside `monthText` in `features/dashboard/monthText.ts`; Dashboard titles and subtitles. No server, API or schema change.

**Performance Goals**: Constitution defaults

**Constraints**: Subtitle uses `fg-secondary` (not `fg-muted`, which is for disabled text only; not a status colour).

**Scale/Scope**: Three cards per currency.

## Constitution Check

| ID | Applies | How the plan complies | Gate / evidence | Status |
|----|---------|-----------------------|-----------------|--------|
| ARC-001 | Yes | Only the titles and subtitle the spec asks for; UI stays in clutch-web. | Review | Pass |
| ENG-001 | Yes | Unit tests for `asOfText` (month lengths, leap years) and the primitive; Dashboard, NetPositionCard, e2e and style-guide tests updated for new titles and subtitles. | Test tasks, quality gates | Pass |
| WEB-001 | Yes | TypeScript; reuse `Card`/`CardTitle`, new token-only `CardDescription`; Title Case titles; AA contrast checked by style-guide axe tests in both themes. | Frontend gates, UI compliance checklist | Pass |

N/A: DOT-001 (no .NET change), DOT-002 (no data access), AUD-001 (no audit), OPS-001 (no service or migration), SEC-001 (no endpoint or auth change), SEC-002 (no secrets), SEC-003 (no new data handled or exposed), SEC-004 (no input), Perf & Observability (no new user action or service).

Style guide sections: §2–3 (cards), §6 (tokens), §7–9 (typography, contrast). Gate: every item in `clutch-ui-style/references/compliance-checklist.md`. No list or table is added or changed.

## Project Structure

### Documentation (this feature)

```text
specs/051-dashboard-as-of-date/
├── plan.md
├── quickstart.md
├── contracts/dashboard-ui.md
└── tasks.md
```

### Source Code (files this feature touches)

```text
src/clutch-web/src/components/ui/card.tsx              # CardDescription
src/clutch-web/src/components/ui/card.test.tsx         # new or extended
src/clutch-web/src/features/dashboard/monthText.ts     # asOfText
src/clutch-web/src/features/dashboard/monthText.test.ts
src/clutch-web/src/features/dashboard/DashboardPage.tsx
src/clutch-web/src/features/dashboard/DashboardPage.test.tsx
src/clutch-web/src/features/dashboard/NetPositionCard.tsx
src/clutch-web/src/features/dashboard/NetPositionCard.test.tsx
src/clutch-web/e2e/dashboard.spec.ts
src/clutch-web/e2e/style-guide.spec.ts
.specify/docs/code-index.md                                       # CardDescription, asOfText
```

**Structure Decision**: Existing layout, following sibling files.

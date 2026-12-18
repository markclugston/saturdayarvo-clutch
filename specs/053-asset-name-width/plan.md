# Implementation Plan: Wider Asset Names

**Branch**: `053-asset-name-width` | **Date**: 2026-12-06 | **Spec**: [spec.md](spec.md)

## Summary

Replace the fixed cap on the asset name with a cap that follows the list's width, so the name column is as wide as its names until the description reaches its 12rem minimum; the description column takes the spare width (user direction, 2026-12-06). Layout shape: [contracts/ui.md](contracts/ui.md).

## Technical Context

**Baseline**: The existing stack and settled decisions in the code (see `.specify/docs/code-index.md`).

**Feature-specific changes**: Cell classes on the Assets list only; no packages, data or endpoint changes.

**Performance Goals**: Constitution defaults

**Constraints**: CSS only, with no width measuring in script; shared list parts (`components/ui/list.tsx`) unchanged.

**Scale/Scope**: One component and its tests.

## Constitution Check

| ID | Applies | How the plan complies | Gate / evidence | Status |
|----|---------|-----------------------|-----------------|--------|
| ARC-001 | Yes | Only the Assets name column changes. | Review | PASS |
| ENG-001 | Yes | Component and browser tests for the new widths. | Test tasks, quality gates | PENDING |
| SEC-001 | Marginal | No boundary, input or dependency change; the completion review still runs. | Independent security review, dependency vulnerability review | PENDING |
| WEB-001 | Yes | Existing list parts and tokens; the full name stays in `title`. | Frontend gates, style-guide browser tests, UI compliance checklist | PENDING |
| Perf & Observability | No new action | Layout only. | Review | PASS |

N/A: DOT-001 (no C#), DOT-002 (no data access), AUD-001 (no audit), OPS-001 (no service change), SEC-002 (no configuration), SEC-003 (no new handling or logging), SEC-004 (no data entry).

Style guide sections: §6, §7–§9, §12. Gate: every item in `clutch-ui-style/references/compliance-checklist.md`.

§12: the Assets list is the reference, so its name width changes the reference rather than departing from it. Truncation, `title`, weight and alignment are unchanged, and no other list has a name column capped this way.

Post-design re-check: unchanged.

## Project Structure

### Documentation (this feature)

```text
specs/053-asset-name-width/
├── plan.md
├── quickstart.md
├── contracts/ui.md
└── tasks.md
```

### Source Code (files this feature touches)

```text
src/clutch-web/src/features/assets/AssetsPage.tsx
src/clutch-web/src/features/assets/AssetsPage.test.tsx
src/clutch-web/e2e/style-guide.spec.ts
```

**Structure Decision**: Existing layout.

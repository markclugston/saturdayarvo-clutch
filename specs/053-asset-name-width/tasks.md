---

description: "Tasks for 053 Wider Asset Names"
---

# Tasks: Wider Asset Names

**Input**: `specs/053-asset-name-width/` (plan.md, spec.md, contracts/ui.md, quickstart.md)

**Tests**: REQUIRED (ENG-001). Write tests first and confirm they fail before implementing.

## Format: `- [ ] T### [P?] [US#?] Description with exact file path`

## Phase 3: User Story 1 - Read Asset Names In Full (Priority: P1) 🎯 MVP

**Goal**: The Assets list shows a name in full when the row has room. | **Independent Test**: At 1920 wide, two long names differing only at the end are both readable.

- [X] T001 [P] [US1] Component tests for the name column per contracts/ui.md (no fixed maximum, `truncate`, `title`, System label) in `src/clutch-web/src/features/assets/AssetsPage.test.tsx` (FR-001, FR-003)
- [X] T002 [P] [US1] Browser test, both themes, 1920 wide: two 100-character mixed-case names differing at the end are not cut, in `src/clutch-web/e2e/style-guide.spec.ts` (FR-001, FR-002, SC-001)
- [X] T003 [US1] In the same spec, test 1024 and 320 wide per quickstart.md: name width, one line, ellipsis, Savings label, with a 500-character description on the long-name row (FR-003, FR-004, SC-002)
- [X] T004 [US1] In the same spec, test valuations and actions at 1024 and 1920, and no sideways list scroll with short names (FR-005, FR-006, SC-003, spec Edge Cases)
- [X] T005 [US1] Change only the Name header/cell classes per contracts/ui.md, CSS only, `components/ui/list.tsx` untouched, in `src/clutch-web/src/features/assets/AssetsPage.tsx` (FR-001 to FR-006)

**Checkpoint**: typecheck, lint and unit tests pass; the new browser tests pass.

---

## Phase N: Completion Gates

- [X] T006 Independent security review of the full diff and dependency vulnerability review (`npm audit --omit=dev` in `src/clutch-web`); record in `specs/053-asset-name-width/validation.md` (SEC-001)
- [X] T007 Validate every UI compliance checklist item in both themes; record each result in `specs/053-asset-name-width/validation.md` (WEB-001, `clutch-ui-style`)
- [X] T008 Run quality gates per quickstart.md and the `clutch-frontend` test cadence (affected browser tests only); record in `specs/053-asset-name-width/validation.md` (ENG-001, WEB-001)

---

## Dependencies & Execution Order

- T001–T004 → T005 → T006–T008.
- T002–T004 share one file: do them in order.

## Parallel Opportunities

- US1: T001 with T002. Gates: T006 with T007.

## Implementation Strategy

MVP = User Story 1, which is the whole feature.

---

description: "Tasks for 060-pin-name-key-casing"
---

# Tasks: Pin Name Key Casing

**Input**: `specs/060-pin-name-key-casing/` (plan.md, spec.md, quickstart.md)

**Tests**: REQUIRED. ENG-001 makes every behaviour change an explicit request for tests. Write
tests first and confirm they fail before implementing.

## Format: `- [ ] T### [P?] [US#?] Description with exact file path`

- **[P]**: parallel-safe (different files, no dependency). **[US#]**: user story label.

## Phase 1: Foundational (blocks all stories)

- [X] T001 Generate `src/clutch-web/src/lib/nameKeyCapitals.json` from the current `NameKey.For` on Windows (one pair per line), per plan.md Feature-specific changes (FR-004)
- [X] T002 Embed the table in `src/Clutch.API/Clutch.API.csproj` as a resource linked from clutch-web, per plan.md Structure Decision (FR-001)

**Checkpoint**: `dotnet build saturdayarvo-clutch.slnx` passes.

---

## Phase 2: User Story 1 - Same Name Rule On Every Host (Priority: P1) 🎯 MVP

**Goal**: Server and browser key every character from the table only. | **Independent Test**: quickstart.md server and browser commands pass; CI API tests pass on Linux.

- [X] T003 [P] [US1] Tests in `tests/Clutch.API.Tests/Unit/Shared/NameKeyTests.cs`: table constraints per plan.md, every code point keys to its table entry or itself; confirm they fail (FR-001, FR-002, FR-003, FR-005)
- [X] T004 [P] [US1] Tests in `src/clutch-web/src/lib/nameKey.test.ts`: every code point keys to its table entry or itself; confirm they fail (FR-002, FR-003, FR-005)
- [X] T005 [US1] `src/Clutch.API/Domain/Shared/NameKey.cs`: look each code point up in the embedded table, no platform casing, until T003 passes (FR-001, FR-003, SC-001)
- [X] T006 [US1] `src/clutch-web/src/lib/nameKey.ts`: look each code point up in the table, removing the platform casing and exception lists, until T004 passes (FR-002, FR-003, SC-002)

**Checkpoint**: `NameKeyTests` and `nameKey.test.ts` pass, shared samples included.

---

## Phase 3: User Story 2 - Stored Names Keep Their Keys (Priority: P1)

**Goal**: No stored key changes. | **Independent Test**: the new keys equal the pre-change Windows keys for every code point.

- [X] T007 [US2] Compare new `NameKey.For` with the pre-change output (T001 pairs) over every code point; record the result in `specs/060-pin-name-key-casing/validation.md` (FR-004, SC-003)

---

## Phase 4: Completion Gates

- [X] T008 [P] Add the table to the name-key row in `.specify/docs/code-index.md`
- [X] T009 Independent security review of the diff (SEC-004, `clutch-security-review`)
- [X] T010 Run completion quality gates (build, affected .NET and web tests, web lint and type check) and record results in `specs/060-pin-name-key-casing/validation.md` (ENG-001, DOT-001, WEB-001)
- [ ] T011 After 059's workflow is pushed, confirm the CI API tests pass on Linux and record the run in `specs/060-pin-name-key-casing/validation.md` (SC-004)

---

## Dependencies & Execution Order

- Foundational → US1 → US2 → Completion Gates.
- T005 needs T002 and T003; T006 needs T001 and T004; T007 needs T005.
- T011 needs a push to `origin`; ask the user first.

## Parallel Opportunities

- US1: T003, T004.
- Gates: T008 with T009.

## Implementation Strategy

MVP = User Story 1, which also delivers US2 when the table is generated from today's server; US2 proves it.

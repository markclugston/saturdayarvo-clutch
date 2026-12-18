---

description: "Tasks for 059-ci-build-test"
---

# Tasks: CI Build And Test

**Input**: `specs/059-ci-build-test/` (plan.md, spec.md, research.md, contracts/test-summary.md, quickstart.md)

**Tests**: REQUIRED (ENG-001). The summary script is test-first with `node:test`; the workflow is validated by real runs on GitHub per quickstart.md.

## Format: `- [ ] T### [P?] [US#?] Description with exact file path`

- **[P]**: parallel-safe (different files, no dependency). **[US#]**: user story label.

No Setup or Foundational phase: the workflow file is created in US1 and nothing else is shared.

---

## Phase 1: User Story 1 - Automatic Build And Test On Change (Priority: P1) 🎯 MVP

**Goal**: Every push builds the solution and web app and runs every suite, reported on the commit and pull request. | **Independent Test**: quickstart.md §2 shows one run per push with both jobs reporting.

- [X] T001 [US1] Create `.github/workflows/ci.yml`: push trigger, permissions, no concurrency cancel, jobs `build-test` and `style-guide` with timeouts per research.md R1 (FR-001, FR-012, SC-001)
- [X] T002 [US1] Add checkout, setup-dotnet and setup-node to both jobs in `.github/workflows/ci.yml`, SHA-pinned with tag comments and hardened per research.md R6 (FR-011)
- [X] T003 [US1] `build-test` job in `.github/workflows/ci.yml`: build `saturdayarvo-clutch.slnx`, `npm ci` and `npm run build` in `src/clutch-web`, install Playwright browsers (FR-002)
- [X] T004 [US1] `build-test` suite steps in `.github/workflows/ci.yml`: API, web unit, browser, real-API browser (dotnet-ef per R5) and the summary script tests, commands and reporters per R2 (FR-003, FR-008)
- [X] T005 [US1] Suite step conditions in `.github/workflows/ci.yml`: each runs after an earlier suite fails but not after its build failed, with no `continue-on-error` (FR-004, FR-005, FR-010)
- [X] T006 [US1] `style-guide` job in `.github/workflows/ci.yml` on `windows-latest`: `npm ci`, browser install, style-guide suite with reporters per R2 (FR-003, FR-008)

**Checkpoint**: workflow parses (`gh workflow view ci.yml` after push) and a run builds and executes every suite.

---

## Phase 2: User Story 2 - See Which Tests Ran And Their Status (Priority: P1)

**Goal**: The run's summary page lists every test per suite with status, totals and failure detail. | **Independent Test**: quickstart.md §1 passes, and a run with one failing test shows it per contracts/test-summary.md.

- [X] T007 [P] [US2] Fixture result files in `.github/scripts/fixtures/` (TRX and JUnit: passed, failed with message and stack, skipped, malformed, names with `|`, `<`, backticks) per contract
- [X] T008 [P] [US2] Tests in `.github/scripts/test-summary.test.mjs` for every rule in contracts/test-summary.md incl. Not Run, unreadable file, escaping, truncation, exit codes; confirm they fail (FR-009, FR-010, SC-005)
- [X] T009 [US2] Implement `.github/scripts/test-summary.mjs` per contracts/test-summary.md, Node built-ins only per research.md R4, until T008 passes (FR-009, FR-010)
- [X] T010 [US2] After each suite in `.github/workflows/ci.yml`, add an `if: always()` step appending the script's output to `$GITHUB_STEP_SUMMARY` per R3 (FR-009, FR-010, FR-012)

**Checkpoint**: quickstart.md §1 passes; a run's summary page shows a section for every suite.

---

## Phase 3: User Story 3 - Built Artifacts Removed After Tests (Priority: P2)

**Goal**: Whatever the outcome, everything the run built or fetched is deleted after results are published. | **Independent Test**: quickstart.md §2 and §3 runs each show the cleanup step ran and zero artifacts.

- [X] T011 [US3] Add a final `Cleanup` step to both jobs in `.github/workflows/ci.yml` after every summary step, per research.md R7 (FR-006, SC-003)
- [X] T012 [US3] Confirm `.github/workflows/ci.yml` has no `upload-artifact`, `actions/cache` or other retained output (FR-007, SC-003)

**Checkpoint**: a run's log shows `Cleanup` in both jobs and the run's artifact count is 0.

---

## Phase 4: Completion Gates

- [X] T013 [P] Add the workflow and summary script to `.specify/docs/code-index.md`
- [ ] T014 Green run per quickstart.md §2; record run ID, one-run-per-commit check, cleanup and zero artifacts in `specs/059-ci-build-test/validation.md` (FR-001, SC-001, SC-003)
- [ ] T015 Failure runs per quickstart.md §3 on a throwaway branch; record results in `specs/059-ci-build-test/validation.md` (FR-004, FR-008, FR-010, SC-002, SC-004, SC-005)
- [X] T016 Review the diff for scope: no deploy, release, caching or test change (ARC-001)
- [X] T017 Independent security review of `.github/workflows/ci.yml` and `.github/scripts/test-summary.mjs` (SEC-001, SEC-002, FR-011, FR-012, `clutch-security-review`)
- [X] T018 Run completion quality gates and record results in `specs/059-ci-build-test/validation.md` (ENG-001, DOT-001, `clutch-dotnet-service`)

---

## Dependencies & Execution Order

- US1 → US2 → US3 → Completion Gates. All three stories edit `.github/workflows/ci.yml`, so its tasks run in order.
- T007 and T008 can start alongside US1; T010 needs T004, T006 and T009; T011 needs T010.
- T014 and T015 push to `origin`; ask the user before pushing. T015's throwaway branch is deleted afterwards.

## Parallel Opportunities

- US1: none (one file).
- US2: T007, T008 (and both in parallel with US1).
- Gates: T013 with T016.

## Implementation Strategy

MVP = User Story 1: a run on every push that fails when anything fails. US2 adds the per-test view; US3 adds cleanup. Each story's checkpoint passes before the next starts.

## Phase 5: Convergence

- [X] T019 Extend the `build-test` `Cleanup` step in `.github/workflows/ci.yml` to also remove the Testcontainers helper image the API tests pull (e.g. `docker image ls -q --filter 'reference=testcontainers/*' | xargs -r docker rmi -f`), so no fetched dependency outlives the run per FR-006 (partial)

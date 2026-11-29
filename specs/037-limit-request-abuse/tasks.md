---

description: "Tasks for Limit Request Abuse"
---

# Tasks: Limit Request Abuse

**Input**: `specs/037-limit-request-abuse/` (plan.md, spec.md, contracts/refusals.md)

**Tests**: REQUIRED (ENG-001). Write tests first and confirm they fail before implementing.

## Format: `- [ ] T### [P?] [US#?] Description with exact file path`

## Phase 1: Setup

- [X] T001 Raise rate limits in test settings in `tests/Clutch.API.Tests/Integration/Accounts/SqlServerFixture.cs` and `src/clutch-web/e2e/start-test-api.mjs` per plan.md

**Checkpoint**: build passes.

---

## Phase 3: User Story 1 - Throttle Sign-In And Registration (Priority: P1) 🎯 MVP

**Goal**: per-address limits on sign-in and registration | **Independent Test**: spec US1 scenarios

- [X] T002 [P] [US1] Integration tests for US1 scenarios, FR-001..FR-005, SC-001..SC-003 and contracts/refusals.md 429 in `tests/Clutch.API.Tests/Integration/Security/AuthRateLimitTests.cs`
- [X] T003 [P] [US1] Rejection counter on meter `Clutch.API.Security` (FR-005) in `src/Clutch.API/Application/Security/SecurityMetrics.cs`
- [X] T004 [US1] Options, policies and rejection response (FR-001, FR-002, FR-003, FR-005, FR-010) in `src/Clutch.API/Api/Security/SecurityRateLimits.cs`
- [X] T005 [US1] Register limiter, middleware and meter in `src/Clutch.API/Program.cs`; apply policies (FR-004 unchanged) in `src/Clutch.API/Api/Security/SecurityEndpoints.cs`

**Checkpoint**: T002 passes.

---

## Phase 4: User Story 2 - Reject Oversized Request Bodies Early (Priority: P2)

**Goal**: endpoint-declared body limits | **Independent Test**: spec US2 scenarios

- [X] T006 [P] [US2] Integration tests per contracts/refusals.md 413 table, declared and undeclared, plus largest valid bodies (FR-006, SC-004) in `tests/Clutch.API.Tests/Integration/Security/RequestBodyLimitTests.cs`
- [X] T007 [US2] Metadata-driven limit for POST, PUT and PATCH (FR-006) in `src/Clutch.API/Api/Endpoints/RequestBodyLimit.cs` and `src/Clutch.API/Program.cs`
- [X] T008 [US2] Declare group limits per plan.md in `src/Clutch.API/Api/Endpoints/{Account,CategoryNode,AvailableBalance,AdminImportLimit,Import,Mortgage,Asset}Endpoints.cs` and `src/Clutch.API/Api/Security/SecurityEndpoints.cs`

**Checkpoint**: T006 and existing mortgage and asset 413 tests pass.

---

## Phase 5: User Story 3 - Check Import Uploads Before Receiving Them (Priority: P3)

**Goal**: admit uploads before reading | **Independent Test**: spec US3 scenarios

- [X] T009 [P] [US3] Integration tests for US3 scenarios, FR-007..FR-009, SC-005 and a missing anti-forgery header on a multipart body in `tests/Clutch.API.Tests/Integration/Imports/ImportUploadAdmissionTests.cs`
- [X] T010 [US3] `AdmitAsync` and admitted `CreateAsync` (FR-007, FR-009) in `src/Clutch.API/Application/Imports/ImportReviewService.cs`
- [X] T011 [US3] Admit before reading and cap the body (FR-007, FR-008, FR-010) in `src/Clutch.API/Api/Endpoints/ImportEndpoints.cs`
- [X] T012 [US3] Refuse API mutations without the anti-forgery header before validation per plan.md in `src/Clutch.API/Program.cs`

**Checkpoint**: T009 and existing import suites pass.

---

## Phase 6: Completion Gates

- [X] T013 Query review: no new queries, the account and attempt queries only move earlier (DOT-002, `clutch-data-access`)
- [X] T014 Audit append-only check of moved audit writes (AUD-001)
- [X] T015 Independent security review of the full diff, including dependency review (SEC-001, SEC-003, SEC-004, OPS-001, `clutch-security-review`)
- [X] T016 Run completion quality gates: build and full API test suite; record results (ENG-001, DOT-001, Perf & Observability)
- [X] T017 Tick the three items in `specs/vulnerability-roadmap.md`

---

## Dependencies & Execution Order

- T004 needs T003; T005 needs T004. T008 needs T007. T011 needs T010.
- T012 and T007 both edit `Program.cs`; T005 also does, so these run in sequence.

## Parallel Opportunities

- US1: T002, T003. US2: T006. US3: T009.

## Implementation Strategy

MVP = User Story 1. Deliver stories incrementally; each must pass its own tests before the next starts.

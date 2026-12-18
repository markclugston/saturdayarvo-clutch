# Feature Specification: CI Build And Test

**Feature Branch**: `059-ci-build-test`

**Created**: 2026-12-07

**Status**: Draft

**Input**: User description: "create a github action that will build this solution and run all the tests. once the tests pass/fail, delete all the built artifacts. i want to be able to see in github what tests ran and their status"

<!--
  Clutch override. Be concise: one line per requirement or scenario, no repetition across
  sections. Behaviour already implemented in the code is settled (see .specify/docs/code-index.md):
  record it as an assumption, never as NEEDS CLARIFICATION.
-->

## Clarifications

### Session 2026-12-07

- Q: Should per-test results go on the run's summary page or as a separate check entry per suite on the pull request? → A: The run's summary page, with read-only workflow permissions and no third-party reporting action; each failed test can be expanded to show its full failure detail (assertion or exception message and stack trace).
- Q: When a branch has an open pull request to `main`, should each push start one run or two? → A: One run per push, on any branch; the pull request shows that run's result for its head commit. Pull requests from forks get no run.

## User Scenarios & Testing *(mandatory)*

### User Story 1 - Automatic Build And Test On Change (Priority: P1)

When a developer pushes to any branch of the repository, the whole solution (API and web app) is built and every test suite runs automatically, and the result is reported on the commit or pull request.

**Why this priority**: It is the whole feature: broken builds and failing tests are caught without anyone running them by hand.

**Independent Test**: Push a commit to a branch with an open pull request and confirm a run starts, builds both parts of the solution, runs every suite and reports pass or fail on the pull request.

**Acceptance Scenarios**:

1. **Given** a commit where the solution builds and all tests pass, **When** it is pushed, **Then** the run reports success.
2. **Given** a commit that fails to build, **When** it is pushed, **Then** the run reports failure and identifies the build step that failed.
3. **Given** a commit where any test in any suite fails, **When** it is pushed, **Then** the run reports failure and its log names the failing tests.
4. **Given** a pull request targeting `main`, **When** a commit is pushed to its branch, **Then** exactly one run starts and its result is shown on the pull request.

---

### User Story 2 - See Which Tests Ran And Their Status (Priority: P1)

From the run on GitHub, a developer sees every test that ran, grouped by suite, each with its status (passed, failed or skipped), plus totals per suite.

**Why this priority**: The user asked to see in GitHub what tests ran and how each went, not just whether the run passed.

**Independent Test**: Push a commit with one deliberately failing test and confirm the run's page on GitHub lists every test from every suite with its status, and shows the failing test's message and stack trace.

**Acceptance Scenarios**:

1. **Given** a finished run, **When** a developer opens it on GitHub, **Then** they see each suite with its passed, failed and skipped counts, and can see every test in it with its status.
2. **Given** a failed test, **When** a developer views the results, **Then** the test is marked failed and expanding it shows the assertion or exception message and stack trace.
3. **Given** a pull request, **When** its run finishes, **Then** the test results can be reached from the pull request's checks.
4. **Given** a suite that did not run because the build failed, **When** a developer views the results, **Then** the suite is shown as not run rather than missing.

---

### User Story 3 - Built Artifacts Removed After Tests (Priority: P2)

Once the tests have finished, whether they passed or failed, everything the run built is deleted.

**Why this priority**: The user asked that no build output outlives the run; it matters only once the run exists.

**Independent Test**: Run once with passing tests and once with a failing test; in both runs confirm the cleanup step ran and no build output remains or is published.

**Acceptance Scenarios**:

1. **Given** the tests passed, **When** the run finishes, **Then** all built artifacts have been deleted.
2. **Given** a test failed, **When** the run finishes, **Then** all built artifacts have still been deleted and the run still reports failure.

---

### Edge Cases

- Build fails before any test runs → cleanup still runs and the run reports the build failure.
- Cleanup itself fails → the run is reported as failed, and a test failure is never hidden by a cleanup success.
- Several pushes to the same branch in quick succession → each commit gets its own reported result.
- A test suite needs a database or a running API → the run provides it, as the suite does locally, rather than skipping the suite.

## Requirements *(mandatory)*

### Functional Requirements

- **FR-001**: System MUST start exactly one run automatically on every push to any branch of the repository; a pull request shows the result of the run for its head commit, and opening or updating a pull request MUST NOT start a second run.
- **FR-002**: System MUST build the .NET solution and the web app on each run.
- **FR-003**: System MUST run every automated test suite: the API tests (including the provider-backed integration tests), the web unit tests, the browser tests, the style-guide browser tests and the real-API browser integration tests.
- **FR-004**: System MUST report the run as failed when any build or test step fails, and as successful only when all of them pass.
- **FR-005**: System MUST run every test suite even when an earlier suite failed, so one run reports all failing suites.
- **FR-006**: System MUST, after the test results are published (FR-009), whatever the tests' outcome, and also after a build failure, delete all built artifacts: compiled output, the web app's production bundle, test output files and reports, and the installed dependencies the run fetched.
- **FR-007**: System MUST NOT publish or retain any built artifact beyond the run; the test results view (FR-009) is the only output kept.
- **FR-008**: System MUST show, in the run log, which step failed and the names of failing tests.
- **FR-009**: System MUST publish, on the run's summary page on GitHub (reachable from a pull request's checks), the results of every test in every suite: the suite, the test name and its status (passed, failed or skipped), and passed, failed and skipped totals per suite. Each failed test MUST be expandable to show its full failure detail: the assertion or exception message and its stack trace.
- **FR-012**: The workflow MUST run with read-only repository permissions and MUST NOT use a third-party action to publish test results.
- **FR-010**: System MUST show a suite that did not run (for example after a build failure) as not run in the results.
- **FR-011**: System MUST NOT require secrets committed to the repository; any credential the tests need is generated for the run or comes from the platform's secret store (SEC-002).

### Constitution Scope

- [ ] Stores, changes or deletes data (DOT-002, OPS-001 migrations)
- [ ] Creates or reads audit records (AUD-001)
- [ ] Adds or changes endpoints, auth or input handling (SEC-001, SEC-004)
- [ ] Handles personal, payment or financial data (SEC-003)
- [ ] Changes UI in clutch-web (WEB-001, style guide)

None apply. Applicable: DOT-001 (build and pass tests), ENG-001 (agent-executable quality gates), SEC-002 (secrets).

## Success Criteria *(mandatory)*

- **SC-001**: 100% of pushes to the repository get exactly one reported build-and-test result without anyone running anything by hand.
- **SC-002**: A deliberately broken build and a deliberately failing test in each suite are each reported as a failed run.
- **SC-003**: In 100% of runs, passing or failing, no built artifact remains or is downloadable after the run ends.
- **SC-004**: A developer can find the failing step and failing test names from the run's log within 2 minutes.
- **SC-005**: For 100% of runs, the number of tests shown per suite on GitHub matches the number that suite ran, and every failing test is listed as failed with its assertion or exception message and stack trace.

## Out Of Scope

- Runs for pull requests opened from forks.

## Assumptions

- The repository is hosted on GitHub (`origin`), and the run uses GitHub-hosted runners, which provide the container support the provider-backed tests already use (`tests/Clutch.API.Tests/Integration/Accounts/SqlServerFixture.cs`).
- Test suites and their commands are the existing ones (`saturdayarvo-clutch.slnx`, `src/clutch-web/package.json` scripts, the Playwright configs in `.specify/docs/code-index.md`); no test is added, changed or skipped.
- The real-API browser integration tests start their own test API as they do locally (`src/clutch-web/e2e/start-test-api.mjs`).
- Trigger: every push to any branch (see Clarifications); pull requests show the push run's result.
- "Built artifacts" means everything the run produced or downloaded in its workspace (FR-006). The test results view on GitHub (FR-009) is not a built artifact: it is how the user sees what ran, so it is kept, and the result files it is made from are deleted afterwards.
- Deployment, release publishing and branch-protection settings are not requested and are not part of this feature (ARC-001).

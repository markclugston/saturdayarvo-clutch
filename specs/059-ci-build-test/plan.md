# Implementation Plan: CI Build And Test

**Branch**: `059-ci-build-test` | **Date**: 2026-12-07 | **Spec**: [spec.md](spec.md)

## Summary

A GitHub Actions workflow runs on every branch push: it builds the .NET solution and the web app, runs every suite (FR-003) with each one continuing after an earlier failure, writes per-test results to the run's summary page, then deletes everything the run built or fetched. A small Node script with no dependencies turns the suites' result files into the summary (contract: [contracts/test-summary.md](contracts/test-summary.md)). Runner layout, result formats and cleanup scope: [research.md](research.md).

## Technical Context

**Baseline**: Existing stack and test commands (`.specify/docs/code-index.md`; `src/clutch-web/package.json`, the three Playwright configs, `tests/Clutch.API.Tests`). No test, config or application code changes.

**Feature-specific changes**:

- New workflow `.github/workflows/ci.yml`: two jobs (R1), first-party `actions/*` only, pinned to full commit SHAs (R6).
- New summary script `.github/scripts/test-summary.mjs` with `node:test` tests and fixture result files (R3, R4).
- Global tool `dotnet-ef` installed in the run, version matching the EF Core packages (R5).
- No new npm or NuGet packages.

**Resolved unknowns** (were NEEDS CLARIFICATION, see [research.md](research.md)):

- Runner OS, given SQL Server containers need Linux and style-guide screenshot baselines are `win32` only → R1.
- Result file formats each runner can emit without new packages → R2.
- How to build the summary with no third-party action → R3, R4.
- What cleanup deletes and how its failure is reported → R7.

**Performance Goals**: Constitution defaults; each job has a timeout (R1).

**Constraints**: `permissions: contents: read`; checkout without persisted credentials; no `actions/cache` and no `upload-artifact` (FR-007); no `${{ }}` expressions of event data inside `run:` scripts (R6); no test skipped or changed.

**Scale/Scope**: About 1,000 API tests (incl. theories), 1,200 web unit tests, 170 browser tests, the style-guide suite with 440 baseline screenshots; each suite gets its own summary step to stay under the 1 MiB per-step summary limit (R3).

## Constitution Check

*GATE: Must pass before Phase 0 research. Re-check after Phase 1 design.*

| ID | Applies | How the plan complies | Gate / evidence | Status |
|----|---------|-----------------------|-----------------|--------|
| ARC-001 | Yes | Only build, test, results and cleanup are added: no deploy, release, lint gate, branch protection or caching. | Review | Pass |
| DOT-001 | Yes | The workflow builds the solution on .NET 10 and runs all API tests, provider-backed ones included, on every push. | Build, tests (green run on GitHub) | Pass |
| ENG-001 | Yes | The summary script has `node:test` tests with fixture files for every status and the not-run case; the workflow is validated by agent-run `gh run` commands in [quickstart.md](quickstart.md), including deliberate failure runs. | Test tasks, quality gates | Pass |
| SEC-001 | Yes | Read-only token, no persisted checkout credentials, SHA-pinned first-party actions, no event data interpolated into scripts, summary text escaped (contract). | Independent security review of the workflow and script | Pass |
| SEC-002 | Yes | No secrets: SQL and certificate passwords are generated per run by the existing fixtures (`SqlServerFixture.cs`, `start-test-api.mjs`); integration user passwords are the existing disposable test values (`e2e/integration-auth.ts`). | Security review | Pass |

N/A: DOT-002 (no schema or query change; provider-backed tests only run), AUD-001 (no audit data), OPS-001 (no service or migration change), SEC-003 (no sensitive data handled; summary shows test output only), SEC-004 (no input handling), WEB-001 (no clutch-web change), Perf & Observability (no user action or service).

Post-design re-check: unchanged, all Pass.

## Project Structure

### Documentation (this feature)

```text
specs/059-ci-build-test/
├── plan.md
├── research.md
├── quickstart.md
├── contracts/
│   └── test-summary.md
└── tasks.md             # /speckit-tasks output
```

No `data-model.md`: no entities or schema.

### Source Code (files this feature touches)

```text
.github/workflows/ci.yml                 # new: workflow (R1, R2, R6, R7)
.github/scripts/test-summary.mjs              # new: result files → summary Markdown (contract)
.github/scripts/test-summary.test.mjs         # new: node:test tests
.github/scripts/fixtures/                     # new: sample TRX and JUnit files (pass, fail, skip, malformed)
.specify/docs/code-index.md                         # pointer to the workflow and summary script
```

**Structure Decision**: Repository scripts live in `scripts/`; CI helpers go in `.github/scripts/` beside them. `.github/workflows/` is new and is not touched by `.specify/tools/sync-agent-config.ps1`, which copies only skills, rules and instructions.

## Complexity Tracking

None.

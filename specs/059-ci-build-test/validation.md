# Validation: CI Build And Test

## Local gates (2026-12-07)

| Gate | Result |
|---|---|
| Summary script tests (`node --test`) | Pass, 10/10 (all 10 failed before the script existed) |
| `dotnet build saturdayarvo-clutch.slnx` | Pass, 0 warnings |
| API tests | No C# changed, so no affected classes; `Unit.Dashboard` (70) run to produce a real TRX |
| Web unit tests | Pass, 2477/2477; summary 385 KB, nothing truncated |
| Browser tests | `navigation.spec.ts` only (37 passed), to produce a real Playwright JUnit file |
| Style-guide and real-API browser tests | Not run locally |
| Workflow YAML parses | Pass (parse only; not yet run by GitHub) |
| `dotnet list package --vulnerable` | Pass, none |
| `npm audit` | 2 existing findings (cross-spawn, minimatch), no dependency changed here; added to `specs/vulnerability-roadmap.md` |

## Scope review (ARC-001)

Pass: no deploy, release, caching, artifact upload, test or config change. One step beyond research.md:
the workflow pulls the SQL Server image before the real-API tests, because `start-test-api.mjs` allows
`docker run` only 60 seconds.

## Security review (SEC-001, SEC-002)

Separate pass over `ci.yml` and `test-summary.mjs`: no findings. Read-only token, no persisted checkout
credentials, first-party actions pinned to commit SHAs, no event data in scripts, no secrets, test
names escaped and failure detail fenced.

## GitHub runs

- T014 green run: **not done** (needs a push).
- T015 failure runs: **not done** (needs a push).

## Convergence (T019)

The `build-test` Cleanup step now also removes the Testcontainers helper image the API tests pull
(`reference=testcontainers/*`), alongside the SQL Server image (FR-006). Workflow YAML re-parsed: Pass.
Not yet exercised on GitHub; T014 and T015 will show it.

# Research: CI Build And Test

**R1 Runners and jobs**
- Decision: job `build-test` on `ubuntu-latest` builds the solution and web app and runs the API tests, web unit tests, browser tests, real-API browser tests and the summary script's own tests. Job `style-guide` on `windows-latest` runs only the style-guide suite. Both trigger on `push` to `branches: ['**']`, no `pull_request` trigger (FR-001), no `concurrency` cancel (each commit keeps its result), `timeout-minutes: 60`.
- Rationale: the SQL Server containers (`SqlServerFixture.cs`, `start-test-api.mjs`) need Linux containers, which Windows runners lack. The style-guide baselines exist only as `*-win32.png` (`e2e/style-guide.spec.ts-snapshots/`); on Linux every screenshot would fail for a missing baseline, and the spec forbids changing tests.
- Risk: rendering on the hosted Windows image may differ from the machine that made the baselines beyond `maxDiffPixelRatio: 0.02`. Such a difference is reported as a failed test, never hidden; fixing baselines is a separate change.
- Alternatives: all on Ubuntu (fails style guide), all on Windows (no Linux containers), add Linux baselines (changes tests).

**R2 Result files**
- Decision: `dotnet test --logger trx --logger "console;verbosity=normal"`; Vitest `--reporter=default --reporter=junit --outputFile.junit=…`; Playwright `--reporter=list,junit` with `PLAYWRIGHT_JUNIT_OUTPUT_NAME`; summary script tests `node --test --test-reporter=spec --test-reporter-destination=stdout --test-reporter=junit --test-reporter-destination=<file> .github/scripts/test-summary.test.mjs`, summarised as `junit` (the file is named because Node 22+ treats arguments as glob patterns). Console reporters keep failing test names in the log (FR-008); the CLI flags override the configs' `reporter: 'list'`, so no config changes.
- Rationale: built-in reporters only; no new packages.

**R3 Publishing results**
- Decision: after each suite, a step with `if: always()` runs the summary script (command in the contract) and appends its Markdown to `$GITHUB_STEP_SUMMARY`. A missing result file renders the suite as Not Run (FR-010). Format: [contracts/test-summary.md](contracts/test-summary.md).
- Rationale: the job summary needs no token permission (FR-012) and is linked from the pull request's checks (FR-009). One step per suite keeps each under GitHub's 1 MiB step-summary limit.
- Alternatives: check runs per suite (needs `checks: write`, rejected in Clarifications), third-party reporter actions (FR-012).

**R4 Summary script**
- Decision: Node ESM with built-ins only, including a small XML reader for the elements and attributes TRX and JUnit use (entities and CDATA decoded). Tests run with `node --test` (command in R2) against fixture files, locally and as a suite in `build-test`.
- Rationale: Node is already required; local PowerShell has only Pester 3.4 and no `pwsh`, so a PowerShell script could not be tested the same way locally and in CI.

**R5 EF tool**
- Decision: `dotnet tool install --global dotnet-ef --version 10.0.14` before the real-API browser tests, matching `Microsoft.EntityFrameworkCore.*` in `Clutch.API.csproj`.
- Rationale: `start-test-api.mjs` runs `dotnet ef database update`, and the repository has no tool manifest.

**R6 Workflow hardening**
- Decision: top-level `permissions: contents: read`; `actions/checkout` with `persist-credentials: false`; `actions/checkout`, `actions/setup-dotnet` (10.0.x), `actions/setup-node` (24, matching `@types/node`) pinned to full commit SHAs with the tag in a comment; no `${{ github.* }}` event values inside `run:`; `npm ci` from the lockfile.

**R7 Cleanup**
- Decision: last step in each job, `if: always()`, `shell: bash`: `git clean -ffdx` in the workspace (bin, obj, dist, node_modules, TestResults, test-results, playwright-report, result files), then `rm -rf` the NuGet package folder, npm cache, Playwright browsers and global dotnet tools (no error when a path is missing). In `build-test` only, remove the SQL Server image if present: `docker image ls -q <image> | xargs -r docker rmi -f`; `style-guide` never pulls it. It has no `continue-on-error`, so its failure fails the job; it cannot turn an earlier failure into success. It runs after every summary step (FR-006).
- Rationale: covers every FR-006 category whatever the earlier outcome; hosted runners are discarded anyway, so this is the explicit guarantee the user asked for.

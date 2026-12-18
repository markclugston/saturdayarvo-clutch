---
paths:
  - "tests/**"
  - "src/clutch-web/src/**/*.test.ts"
  - "src/clutch-web/src/**/*.test.tsx"
  - "src/clutch-web/e2e/**"
---
# ENG-001 Testing

Write each task's tests first and see them fail, then the code. Tick a task `[X]` only when its code and every test it names exist and have run, one task at a time; never in bulk. Before reporting completion, check every test named in tasks.md and the spec against the tests written, and report a missing one by name; passing gates prove only the tests that exist.

Use `clutch-dotnet-service` (xUnit, NSubstitute, WebApplicationFactory) or `clutch-frontend` (component and browser tests) for test tooling. Follow the test cadence there: run only affected tests per task, phase end and completion. Which tests are affected is computed by `node scripts/affected-tests.mjs` (plan) and `--run` (run and record), never chosen by hand; add tests to its plan, never drop them. Run `--run` after the last change and before every commit: the pre-commit hook refuses content it did not verify. It skips what already passed and is unaffected, so never rerun tests, builds or reviews by hand after a small edit. Local runs cover only the functionality changed; CI runs every suite. Never run a whole .NET test project or browser suite unless the user asks. Never claim a check passed when it failed or could not run.

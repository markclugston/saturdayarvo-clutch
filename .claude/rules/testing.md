---
paths:
  - "tests/**"
  - "src/clutch-web/src/**/*.test.ts"
  - "src/clutch-web/src/**/*.test.tsx"
  - "src/clutch-web/e2e/**"
---
# ENG-001 Testing

Use `clutch-dotnet-service` (xUnit, NSubstitute, WebApplicationFactory) or `clutch-frontend` (component and browser tests) for test tooling. Follow the test cadence there: run only affected tests per task, phase end and completion. Which tests are affected is computed by `node scripts/affected-tests.mjs` (plan) and `--run` (run and record), never chosen by hand; add tests to its plan, never drop them. Run `--run` after the last change and before every commit: the pre-commit hook refuses content it did not verify. Never run a whole .NET test project or browser suite unless the selector plans it or the user asks. Never claim a check passed when it failed or could not run.

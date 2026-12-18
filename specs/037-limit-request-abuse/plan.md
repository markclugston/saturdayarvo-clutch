# Implementation Plan: Limit Request Abuse

**Branch**: `037-limit-request-abuse` | **Date**: 2026-11-29 | **Spec**: [spec.md](spec.md)

## Summary

Closes the three open items in `specs/vulnerability-roadmap.md`. Sign-in and registration get per-address fixed-window rate limits, using ASP.NET Core's built-in rate limiter. Request body limits move from path prefixes to endpoint metadata, and the listed endpoint groups declare their limits. The import upload is admitted before its body is read: ownership, the attempt limit and the declared size are checked first, and the body is then read through a length cap.

## Technical Context

**Baseline**: The existing stack and settled decisions in the code (see `.specify/docs/code-index.md`).

**Feature-specific changes**:
- No new packages. Rate limiting is in the shared framework (`Microsoft.AspNetCore.RateLimiting`).
- `Program.cs`: `AddRateLimiter` and `UseRateLimiter`, placed before body limits and anti-forgery so a refused request costs nothing more. Also the `Clutch.API.Security` meter and a single `UseRequestBodyLimits()` in place of the two path calls.
- Rate limit options are bound from `Security:RateLimits`. Defaults (FR-001, FR-002): sign-in 10 per minute per address, registration 5 per hour per address, no queueing. The source is the IPv4 address, or an IPv6 address's /64 prefix (found by the security review: one host can rotate through a /64). Requests with no address share the partition `unknown`. A refusal returns 429 with `Retry-After` (contracts/refusals.md), logs a warning naming only the endpoint, and adds to `clutch.security.rate_limit.rejections{endpoint}`.
- `RequestBodyLimit.cs`: reads `IRequestSizeLimitMetadata` from the matched endpoint (routing runs first in `WebApplication`) and applies to POST, PUT and PATCH. Its declared and undeclared handling is unchanged. Limits by group: `/api/security` 4 KB; `/api/accounts` (account), `/api/category-nodes`, `/api/accounts/{id}/available-balances`, `/api/admin/import-limits` and import confirm 16 KB. Mortgages (32 KB) and assets (64 KB) keep their values, declared on their groups.
- Anti-forgery middleware: an API mutation with no `X-CSRF-TOKEN` header is refused with the existing 400 before `IsRequestValidAsync`. Without this, the anti-forgery token store would read a multipart form in full looking for a form token, before authorization. The web client always sends the header (`src/clutch-web/src/lib/api/client.ts`).
- `ImportReviewService`: `AdmitAsync(owner, accountId, declaredBytes)` performs FR-007 and returns an admission. `CreateAsync(owner, admission, …)` performs the remaining steps, and the existing `CreateAsync` signature composes the two. The size check against the real file length stays (spec edge case).
- `ImportEndpoints` upload: calls `AdmitAsync` before `HasFormContentType`/`ReadFormAsync`, then wraps the body in a stream capped at `MaxFileSizeBytes` + 64 KB form allowance. Going past the cap throws the 413 `BadHttpRequestException` already mapped to the file-too-large response (FR-008). The test settings raise the rate limits: `SqlServerFixture` and `e2e/start-test-api.mjs`.

**Performance Goals**: Constitution defaults.

**Constraints**: Rate limits are held in memory per instance (spec Assumptions). No schema change.

**Scale/Scope**: API only; about 8 source files and their tests.

## Constitution Check

| ID | Applies | How the plan complies | Gate / evidence | Status |
|----|---------|-----------------------|-----------------|--------|
| ARC-001 | Yes | Only the roadmap fixes; limit settings exist only so tests are not refused. | Review | Pass |
| DOT-001 | Yes | .NET 10 and framework rate limiter; build and all tests pass. | Build, tests | Pending |
| DOT-002 | Yes | No new queries; the attempt limiter and account query are reused, only called earlier. | Query review (no new SQL), SQL Server integration tests | Pending |
| AUD-001 | Yes | Existing `RateLimitExceeded` and `FileSizeLimitExceeded` events are appended, now before the body is read; no updates. | Audit append-only check | Pending |
| ENG-001 | Yes | Integration tests for every FR; existing suites stay green. | Test tasks, quality gates | Pending |
| OPS-001 | Yes | Structured warning on refusal without credentials; no migration. | Logging review | Pending |
| SEC-001 | Yes | Boundary controls: rate limit, body caps, pre-read admission, header-first anti-forgery. | Independent OWASP review, dependency review | Pending |
| SEC-003 | Yes | Logs and responses never contain email, password or body content (FR-005, FR-010). | Security review | Pending |
| SEC-004 | Yes | Refusals use the existing ProblemDetails shapes; oversize bodies are rejected before validation reads them. | Tests, security review | Pending |
| Perf & Observability | Yes | New rejection counter on a registered meter. | Metric test | Pending |

N/A: SEC-002 (no secrets), WEB-001 (no UI change; the sign-in screen already shows the refusal's detail).

## Project Structure

### Documentation (this feature)

```text
specs/037-limit-request-abuse/
├── plan.md
├── quickstart.md
├── contracts/refusals.md
└── tasks.md
```

### Source Code (files this feature touches)

```text
src/Clutch.API/Program.cs
src/Clutch.API/Api/Security/SecurityEndpoints.cs
src/Clutch.API/Api/Security/SecurityRateLimits.cs              # new: options, policies, rejection
src/Clutch.API/Application/Security/SecurityMetrics.cs         # new
src/Clutch.API/Api/Endpoints/RequestBodyLimit.cs
src/Clutch.API/Api/Endpoints/{Account,CategoryNode,AvailableBalance,AdminImportLimit,Import,Mortgage,Asset}Endpoints.cs
src/Clutch.API/Application/Imports/ImportReviewService.cs
tests/Clutch.API.Tests/Integration/Accounts/SqlServerFixture.cs
tests/Clutch.API.Tests/Integration/Security/AuthRateLimitTests.cs   # new
tests/Clutch.API.Tests/Integration/Security/RequestBodyLimitTests.cs # new
tests/Clutch.API.Tests/Integration/Imports/ImportUploadAdmissionTests.cs # new
src/clutch-web/e2e/start-test-api.mjs
specs/vulnerability-roadmap.md
```

**Structure Decision**: Existing layout. Metrics go beside the other `Application/<Area>/…Metrics.cs` files.

## Complexity Tracking

None.

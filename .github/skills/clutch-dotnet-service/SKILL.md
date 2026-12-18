---
name: "clutch-dotnet-service"
description: "Clutch .NET service rules, operations, tests and quality gates (DOT-001, OPS-001, ENG-001). Use when planning, writing, testing or reviewing C# code."
metadata:
  author: "saturdayarvo-clutch"
  governs: "DOT-001, OPS-001, ENG-001 (.NET)"
---

# Clutch .NET Services

For database work also load `clutch-data-access`. For endpoints, auth, input handling or logging
of user data also load `clutch-security-review`.

## Source of truth

The code defines the service conventions. Read it rather than restating it here; locations are in
`.specify/docs/code-index.md`.

| Concern | Authoritative implementation |
|---|---|
| Target framework, nullable, implicit usings, warnings as errors, code-style enforcement | `src/Clutch.API/Clutch.API.csproj`, `tests/Clutch.API.Tests/Clutch.API.Tests.csproj` |
| Service registration, middleware, health checks, OpenTelemetry meters | `src/Clutch.API/Program.cs` |
| Error responses (RFC 9457 ProblemDetails) | `src/Clutch.API/Api/ProblemDetails/` |
| Endpoint, use-case, domain and metrics patterns | sibling files in `Api/Endpoints/`, `Application/<Area>/`, `Domain/<Area>/` |
| Test frameworks and patterns (unit, HTTP-level, Docker SQL Server) | the test `.csproj` and a sibling test in `tests/Clutch.API.Tests/` |

Follow the nearest sibling's pattern. Do not change project settings without an approved plan. If
the code and this skill disagree, raise it; do not pick a side.

## Rules no tool enforces (review)

There is no `.editorconfig` with project naming or analyzer rules, so review these:

- Use async APIs for I/O. Async methods use the `Async` suffix unless the framework constrains the name.
- Dispose resources deterministically. Await async disposal.
- `CancellationToken` flows through I/O paths. Apply appropriate I/O timeouts.
- Retries are bounded and safe (idempotent operations only, with backoff).
- Avoid exceptions for expected control flow. Use the Result pattern or typed validation failures as the existing use cases do.
- Error responses use the established ProblemDetails handling and never disclose sensitive information.
- Domain logic stays independent of HTTP, persistence and providers (ARC-001).

## Operations (OPS-001)

- Structured logging with message templates. Never log credentials, tokens or sensitive data; redact or omit.
- New or changed behaviour registers health checks and OpenTelemetry metrics the way existing areas do.
- Every metric carries a description meeting the constitution (Performance & Observability); `MetricDescriptionTests` fails on a missing one, and its wording is reviewed. A new meter is added to `TelemetryMeters.Names`.

## Testing (ENG-001)

- Behaviour changes require automated tests, following the existing test patterns.
- Substitute only boundaries (external services, clocks, providers), never domain behaviour.
- Critical database behaviour uses provider-backed integration tests (see `clutch-data-access`).

## Test cadence

Test first (ENG-001): for each task, write its tests and see them fail before writing the code, then
run the affected tests until they pass. A task is done only when the tests it names exist.

Run from the repository root against the solution and test project (`.specify/docs/code-index.md`).
Integration tests that use the Docker SQL Server fixture are slow, so keep them out of per-task
runs. They are marked with a `Trait`; read it from the integration tests rather than assuming it.

| When | Run |
|---|---|
| After each task | Affected tests only, excluding the Docker trait: `dotnet test <test project> -v q --filter "<Trait>!=<value>&FullyQualifiedName~<Class>"` |
| After a task that changes persistence | Only the affected Docker-backed tests: `--filter "<Trait>=<value>&FullyQualifiedName~<Class>"` |
| End of each phase | Build, then the affected test classes except the Docker trait, once |
| Completion, and before every commit | `node scripts/affected-tests.mjs --run`, then the dependency scan below |

- The affected-tests selector (ENG-001, `.specify/docs/code-index.md`) picks the test classes: the test
  folders of each changed area in `scripts/affected-tests.json`, every test class that names a
  changed type, and changed test classes themselves; server wiring (`Program.cs`, DI, shared endpoint
  plumbing) gets a startup check, and CI runs the whole project. It also plans the real-API browser
  specs that use the changed endpoints. Use its plan for per-task filters too; add classes, never drop them.
- Never run the whole test project unless the user asks: CI runs it.
- A new area (a folder under `Application/`, `Domain/`, an endpoint file) adds its entry to
  `scripts/affected-tests.json` in the same change, or the selector stops and CI fails.
- Before completion, don't rerun a gate unless code it covers changed since it last passed. A fix
  reruns only the test classes covering the fixed code.
- Once the completion gates have run, a change (a gate fix, or the user's feedback after
  implementation) means running the selector again: it repeats only what covers the change
  (ENG-001, `clutch-constitution-check` §4).
- The affected Docker-backed tests and the dependency scan run at completion, not per task.

## Quality gates (completion)

Use quiet output and report failures only:

1. `dotnet build <solution> -v q -clp:ErrorsOnly`
2. The selector's `.NET tests` step (`node scripts/affected-tests.mjs --run` runs 1 and 2 with the rest of the plan; Docker-backed tests included)
3. `dotnet list <solution> package --vulnerable --include-transitive`

Never paste passing test lists or full logs into the chat. After a change once these gates have
run, rerun the selector on the final code and the scan only if packages changed, then report the results. Never report a gate as passed when it failed or
could not run.

# SaturdayArvo Clutch Constitution

**Version**: 1.18.0 | **Last Amended**: 2026-12-19

## Governance
Source of truth: the running code, its lint rules and its automated tests define implementation (design tokens, components, patterns, conventions). This constitution defines obligations, governance and process. Specifications define intent.
Precedence for obligations: 1. Constitution 2. `clutch-*` skills and path-scoped instructions 3. Reference documentation. Guidance documents must reference implementation in code, not restate it; `.specify/docs/code-index.md` locates it.
Conflicts between code and guidance, or between guidance documents, must be raised and must not be silently waived or resolved by picking a side. Constitutional violations are CRITICAL findings.
Each heading names the skill holding the process for that requirement. The procedure for applying this constitution is in `clutch-constitution-check`.

## ARC-001 Architecture Boundaries
- Specifications govern implementation.
- Do not add unrequested features.
- Domain logic must remain independent from HTTP, persistence and providers.
- UI belongs in clutch-web.
- .NET UI applications are prohibited.

## DOT-001 .NET Services · `clutch-dotnet-service`
- Target .NET 10 or newer.
- Projects must build and pass tests for supported targets.

## DOT-002 Data Access · `clutch-data-access`
- EF Core is the only database access mechanism.
- Database changes require independent query review.
- Critical database behaviour requires provider-backed integration tests.

## AUD-001 Audit Data · `clutch-data-access`
- Audit data must be stored only in the Audit table.
- Audit records are append-only; existing audit rows must never be updated or deleted.

## ENG-001 Testing And Quality Gates · `clutch-constitution-check`
- Behaviour changes require automated tests.
- Every feature explicitly requests tests: tasks.md must include test tasks for every behaviour change.
- Tests come first. During implementation each test task runs before the code task it covers: the tests are written and seen to fail for the intended reason, then the code makes them pass. Code written first is a CRITICAL finding, whatever its tests later show.
- A task is ticked `[X]` only when everything it names exists and has run: its code, and every test file or scenario it names. Ticking is done one task at a time, after that task's own check. A task is never ticked in bulk, from memory or because the gates passed. A test task that names a file is not complete until that file exists (`.specify/tools/check-task-evidence.mjs` enforces this).
- Passing gates prove only the tests that exist. Before reporting completion, compare every test named in tasks.md and in the spec's scenarios with the tests written. A promised test that was not written is reported by name as not done, the task stays unticked, and completion is not claimed. Reducing a task's scope is the user's decision, never silent.
- Completion requires all applicable tests and checks to pass; blocking findings prevent completion.
- Gate results hold only for the code they ran against. A change made after the gates ran, including one the user requests from their own testing, requires the checks covering that change to rerun on the final code before the work is reported complete or committed. An earlier pass in the same uncommitted work still holds for everything the change cannot affect, and reviews and checklist items are revisited only where the change touches what they assessed. A web change to layout or comments alone needs only the build and lint.
- Agent-executable validation is required; manual testing is not a required gate.
- Which checks a change needs is computed, not judged: the affected-tests selector (`.specify/docs/code-index.md`) derives the builds, lint, unit, .NET and browser tests from the changed files, through the web import graph and a coverage map. An agent may add checks to its plan, never drop one. Local runs test only the functionality that changed: a change to shared components, configuration, dependencies, browser test helpers or server wiring gets a startup check, not every test that depends on it. CI runs every suite on each push, and a failure there is fixed before the work counts as delivered. Whole suites run locally only when the user asks.
- No commit without verification: every check in the selector's plan must have passed, on the content being committed or earlier in the same uncommitted work with nothing it covers changed since (the selector decides this), and the pre-commit hook refuses anything else. One exception: edits made after a passing run that need only quick checks (documents, validation notes, task ticks, checked scripts) are verified by the hook running those checks itself. A blocked check (Docker down, a port in use) is not a pass. Waiving a check or bypassing the hook requires the user's explicit approval for that commit, reported with the waived check's name.
- The coverage map must cover every browser spec, web feature and API source file. A change that adds a spec, a feature or an API area adds its map entry in the same change; CI checks the map.
- A test that fails and then passes on retry is a defect: fix its cause (usually a missing wait for the state it checks) in the change that saw it, never ship past it.
- Failed or blocked checks must be reported.

## OPS-001 Operations · `clutch-dotnet-service`, `clutch-data-access`
- Structured logging and appropriate health checks required.
- Migration reviews required, with rollback or backfill planning when applicable.

## SEC-001 Security · `clutch-security-review`
- Security enforced at system boundaries.
- Authorization required for protected operations.
- Untrusted input validation required.
- Independent OWASP Top 10 review and dependency vulnerability review required.
- Security findings block completion until remediated and verified.

## SEC-002 Secrets · `clutch-security-review`
- Secrets must not be committed; approved secret storage is required.

## SEC-003 Sensitive Data · `clutch-security-review`
- Sensitive information must not be logged or disclosed in error responses.
- Payment and financial information requires approved handling controls.

## SEC-004 Data Validation · `clutch-security-review`, `clutch-frontend`
- All data must pass two independent forms of validation; neither may be omitted.
- Data entered through the UI must be validated in the UI, with validation errors shown in the UI, for user experience.
- All data must also be validated on the server at the earliest opportunity, for data correctness and security. UI validation never substitutes for server validation.
- Validation must be complete and correct: every field and rule that defines valid data is enforced, in both places.
- Failed server validation must return an error to the caller that identifies each failing field and why it failed.
- Validation errors must not disclose server-side implementation details or anything the OWASP guidance prohibits exposing (stack traces, internal paths, types, queries, framework or version information).
- A data validation gap is a vulnerability: a field or rule enforced in the UI but not on the server or the reverse, a rule that differs between them, or a server failure that does not name the failing field and why. Every gap must be recorded in `specs/vulnerability-roadmap.md` when found, and ticked off, naming the feature that fixed it, when it is addressed.

## WEB-001 Frontend · `clutch-frontend`, `clutch-ui-style`
- TypeScript required.
- Accessibility required: WCAG 2.2 AA.
- Frontend tests and quality gates required.
- Third-party UI code requires independent security review.
- Visible labels, headings and button text must use Title Case.
- Percentage (%) and currency ($) entry controls must never display characters that cannot form a valid value, and must show the formatted value when focus leaves the field. They reuse the established implementation (`.specify/docs/code-index.md`).
- Whole-number entry controls must never display characters that cannot form a valid value, and when focus leaves the field must show the value formatted as currency amounts are, with no currency symbol and no decimal places. They reuse the same implementation.
- Numeric and currency entry controls must be right aligned. Enforced by the `clutch/numeric-align` lint rule and the `FloatingField` primitive (`.specify/docs/code-index.md`).
- Displayed numbers, currency amounts and rates may be left aligned.
- UI work must apply the style guide: the design system implemented in code and its enforcing lint rule and browser tests. Plans must identify the applicable style guide sections and name its compliance checklist as a Constitution Check gate. The completion review must record a result for every checklist item.
- Style-guide rule changes are made in code first (tokens, primitives, lint rule, browser tests); guidance that references them is updated in the same change.
- Every list must follow the style guide's list standard: the headers, line styles, scrolling, general styling, behaviour, and edit and remove controls of the Assets list, the reference implementation (`.specify/docs/code-index.md`).
- A list may deviate from the list standard only with the user's explicit approval of that deviation, obtained before it is built and recorded in the plan. A written justification, a differing existing list or an agent's judgment is not approval. An unapproved deviation is a CRITICAL finding.
- Every card (group of content) must follow the style guide's card standard: the shared card primitive with its padding, the shared header with the same title font, size and placement, and the same spacing, as the reference cards (`.specify/docs/code-index.md`). Enforced in part by the `clutch/style-tokens` lint rule. A card may deviate only under the same approval rule as a list.

## Performance & Observability · `clutch-dotnet-service`
- User-initiated actions must provide visible feedback within 500ms or show progress.
- OpenTelemetry metrics required.
- Every metric carries a description, exported with it, that says in plain English what it records, what its unit and any split represent, and why it matters. Descriptions are written for a reader who does not know the code and never contain credentials, tokens, personal or financial data. Enforced by an automated test (`.specify/docs/code-index.md`).

## Workflow and Delivery Gates
- Spec Kit is mandatory: /speckit-specify, /speckit-plan, /speckit-tasks, /speckit-implement (following this constitution), and /speckit-converge before completion.
- Plans must include a Constitution Check covering all applicable requirement IDs.
- tasks.md must include a task for every gate the Constitution Check requires (tests, query and migration reviews, security review, UI compliance checklist, quality gates).
- Delivery requires: applicable requirements identified, Constitution Check completed, tests pass, and required database and security reviews completed.

## Amendments
Amendments require rationale, version update and review. Semantic versioning applies.

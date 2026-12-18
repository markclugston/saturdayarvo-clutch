---
description: "Generate an actionable, dependency-ordered tasks.md for the feature based on available design artifacts."
strategy: wrap
---

## Clutch Rules

These take precedence over any conflicting instruction below.

- Find code through the spec's `## Affected Code`, the plan and `.specify/docs/code-index.md`; read only what a task's file path needs. Do not dispatch subagents.
- Tests are REQUIRED, not optional: ENG-001 requires test tasks for every behaviour change.
- Order tests first: within each user story phase, every test task comes before the code task it covers, and the code task ends with the test task's ID ("T013 passes"). Name each test file in backticks (`Integration/FooTests.cs`): the evidence check reads those names.
- Never plan tests after the code they cover, or in a final catch-all phase.
- Cite, do not restate: every FR, and every success criterion needing buildable work, is cited by ID in at least one task. Never quote or copy a constraint into a task, even where the instructions below say to; cite the entity or FR ID.
- After writing `tasks.md`, run `.\.specify\tools\check-spec-artifacts.ps1` and fix its ERROR lines before reporting completion. If errors remain after two runs, report them.

{CORE_TEMPLATE}

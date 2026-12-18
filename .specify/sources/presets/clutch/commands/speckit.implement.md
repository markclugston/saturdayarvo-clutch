---
description: "Execute the implementation plan by processing and executing all tasks defined in tasks.md"
strategy: wrap
---

## Clutch Rules

These take precedence over any conflicting instruction below.

- Find code through the spec's `## Affected Code`, the plan and `.specify/docs/code-index.md`. When a file you need is missing from both, add it to `## Affected Code` and add or fix the index row (full paths).
- Tests first (ENG-001): for each task, write its tests and see them fail for the intended reason, then write the code and run the affected tests until they pass. Where a test task precedes a code task in tasks.md, do the test task first. Code written before its tests is a CRITICAL finding.
- Tick `[X]` one task at a time, straight after that task's own check. Never tick in bulk, from memory or because the gates passed. A task is ticked only when its code and every test file or scenario it names exist and have run. A task that names a test file you did not write stays unticked.
- If a test cannot be written, stop and say so. Leave the task unticked and name what is missing. Never tick it, shrink it or drop it quietly: reducing a task is the user's decision.
- Before the completion report, list every test named in `tasks.md` and in the spec's scenarios and check each against the tests written. Run `node .\.specify\tools\check-task-evidence.mjs specs\<feature>\tasks.md`. Report any missing test by name as not done, with its task unticked. Passing gates prove only the tests that exist, so never report completion on gates alone.
- The completion report states what was not built or not tested before it states what passed.

{CORE_TEMPLATE}

---
name: "clutch-constitution-check"
description: "How to apply the Clutch constitution: Constitution Check, gate tasks, completion review. Use when planning, checking compliance, or before declaring work complete."
metadata:
  author: "saturdayarvo-clutch"
  governs: "Constitution governance, ENG-001 completion"
---

# Clutch Constitution Check

The constitution (`.specify/memory/constitution.md`) holds the binding rules. This skill holds the
procedure for applying them. Constitutional violations are CRITICAL findings.

## 1. Identify applicable requirement IDs (before planning)

| ID | Applies when the feature… | Load skill |
|---|---|---|
| ARC-001 | always | — |
| ENG-001 | always | `clutch-dotnet-service` / `clutch-frontend` for test tooling |
| DOT-001 | adds or changes C# code or projects | `clutch-dotnet-service` |
| OPS-001 | adds or changes a service, its runtime behaviour, or a migration | `clutch-dotnet-service`, `clutch-data-access` |
| DOT-002 | touches EF Core, queries, schema or migrations | `clutch-data-access` |
| AUD-001 | creates, reads or changes audit records | `clutch-data-access` |
| SEC-001 | adds or changes endpoints, auth, input handling or dependencies | `clutch-security-review` |
| SEC-002 | touches configuration, credentials or integrations | `clutch-security-review` |
| SEC-003 | handles personal, payment or financial data, logging or error responses | `clutch-security-review` |
| SEC-004 | accepts or changes data entry or input validation | `clutch-security-review`, `clutch-frontend` |
| WEB-001 | touches `src/clutch-web` | `clutch-frontend`, `clutch-ui-style` |
| Perf & Observability | adds user-initiated actions or service behaviour | `clutch-dotnet-service` / `clutch-frontend` |

Load only the skills for the IDs that apply. When unsure whether an ID applies, include it and
say why it is marginal.

## 2. Write the Constitution Check (plan)

Fill the plan's Constitution Check section with one row per applicable ID, then name every other
ID on one N/A line with a short reason:

```markdown
| ID | Applies | How the plan complies | Gate / evidence | Status |
|----|---------|-----------------------|-----------------|--------|
| ARC-001 | Yes | Domain logic in X, no HTTP types in domain | Review | PASS |
| DOT-002 | Yes | New query in Y; independent query review planned | Query review checklist | PENDING |

N/A: WEB-001 (no clutch-web changes)
```

- When WEB-001 applies: list the applicable style guide sections (by §) and name
  `clutch-ui-style/references/compliance-checklist.md` as a gate. Do not copy it into the plan.
- When the feature adds or changes a list or table: §12 is an applicable section. A difference
  from it needs the user's explicit approval (WEB-001): ask before planning it, and keep the WEB-001
  row PENDING until answered. Record the date and the user's words in Complexity Tracking.
- Any deviation goes in the plan's Complexity Tracking table with a justification. An unjustified
  deviation, or an unapproved list deviation, is a CRITICAL finding.
- Re-evaluate the Constitution Check after design (Phase 1).

## 3. Tasks

Every gate marked PENDING in the Constitution Check needs a task: tests, the independent query
review, the migration review, the security review, the UI checklist validation, and the quality gates.
Add them when tasks.md is generated, not later. Missing gate tasks make `/speckit-converge` create
fix-up tasks, which means another implement and converge run.

- Every user story phase includes its test tasks (ENG-001 counts as an explicit request for tests).
- Each test task precedes the code task it covers, and the code task names the test task it satisfies
  (for example "T013 passes"). Do not put a story's tests after its code or in a final phase.

## 3a. Implementing tasks (ENG-001)

Work one task at a time, in tasks.md order:

1. Write the task's tests first, run them, and see them fail for the intended reason.
2. Write the code. Run the affected tests until they pass.
3. Tick the task `[X]` now, never later and never in bulk. A task is ticked only when its code and
   every test file or scenario it names exist and have run. A task that names a file you did not
   write stays unticked.
4. If a test cannot be written (no seam, not testable agent-side), stop and say so. Leave the task
   unticked and name what is missing. Do not tick it and do not drop it quietly.

Before reporting completion, list every test named in tasks.md and in the spec's scenarios and
check each against the tests written. Report a missing one by name as not done. Never report
completion because the gates passed: they prove only the tests that exist.
- The independent query, migration and security reviews run once per feature over the full diff,
  in the final phase, not after each task.

## 4. Completion review (delivery gates)

Work is complete only when all of these hold. Record each with evidence:

- [ ] Applicable requirement IDs identified
- [ ] Constitution Check completed, with no unjustified deviations
- [ ] Every test named in tasks.md and the spec's scenarios exists, and every task is ticked only for work that exists (`.specify/tools/check-task-evidence.mjs`)
- [ ] All applicable automated tests and quality gates pass (see the domain skills for the commands)
- [ ] Required database reviews completed (`clutch-data-access`)
- [ ] Independent security review completed and all findings remediated and verified (`clutch-security-review`). Vulnerabilities outside the diff go to `specs/vulnerability-roadmap.md` and do not block
- [ ] Every validation gap found (SEC-004) is in `specs/vulnerability-roadmap.md`, and every item this feature fixed is ticked with "fixed in <feature folder>" (`clutch-security-review`)
- [ ] Every UI compliance checklist item validated and its result recorded, if WEB-001 applies
- [ ] Every list difference from `clutch-ui-style` §12 has the user's explicit approval recorded
- [ ] No blocking findings remain

Reporting rules:

- Validation must be agent-executable. Manual testing is not a required gate. Browser,
  accessibility, integration and other automated validation replace manual verification.
- Participant usability studies are not acceptance criteria.
- Gates hold only for the code they ran against (ENG-001). The final gate run starts after the last
  change. If anything changes after a gate passed, rerun every completion gate on the final code:
  a fix for a failing gate, and every change the user asks for after `/speckit-implement` (feedback
  from their own testing), even a one-line style tweak. Run `node scripts/affected-tests.mjs --run`
  on the final code: it plans every check the whole uncommitted feature diff needs and records the
  tree it verified, which the pre-commit hook requires. Record the rerun in validation.md, replacing
  the earlier results, and only then report the work complete or commit it. Follow the test cadence
  in the domain skills.
- Never commit with `--no-verify` and never `--waive` a step without the user's explicit approval
  for that commit. Report every waived step by name.
- Report every failed or blocked check. Never claim a check passed when it failed or could not run.

## Spec Kit order

specify → (clarify) → plan → tasks → (analyze, checklist) → implement → converge. Converge is
required before completion.

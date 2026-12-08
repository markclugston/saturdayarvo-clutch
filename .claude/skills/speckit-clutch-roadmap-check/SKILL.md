---
name: speckit-clutch-roadmap-check
description: Mark roadmap items completed by this feature
compatibility: Requires spec-kit project structure with .specify/ directory
metadata:
  author: saturdayarvo-clutch
  source: extension:clutch
user-invocable: true
disable-model-invocation: false
---

# Clutch Roadmap Check Skill

# Roadmap Check

1. Run `.specify/scripts/powershell/check-prerequisites.ps1 -Json -PathsOnly` from the repo root and take FEATURE_DIR. Read its `spec.md` and `tasks.md`, and the feature's changes: committed on this feature's branch, uncommitted and untracked.
2. Read `specs/roadmap.md` and `specs/vulnerability-roadmap.md`. Consider only open items (`[]` or `[ ]`).
3. Mark an item completed only when this feature fully delivers it, judged from the code and tests, not from the spec's intent alone. If an item is only partly done, leave it open and report what remains. If unsure, leave it open and report it.
4. For each completed item:
   - `specs/roadmap.md`: change `[]` to `[x]`. Mark a parent item only when all of its `-` sub-points are delivered.
   - `specs/vulnerability-roadmap.md`: change `[]` to `[x]` and end the entry with `fixed in <feature directory name>.`, matching the existing entries.
   Change nothing else: no rewording, reordering, new items, or edits to items that are accepted and not to be fixed.
5. Report each item marked completed (file and line) and each item left open that this feature touched, with the reason. If none, report "Roadmap check: no roadmap items completed".

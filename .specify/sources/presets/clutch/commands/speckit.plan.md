---
description: "Execute the implementation planning workflow using the plan template to generate design artifacts."
strategy: wrap
---

## Clutch Rules

These take precedence over any conflicting instruction below.

- Phase 0 replaces the version below: take only the NEEDS CLARIFICATION items in Technical Context. If there are none, skip the phase and write no `research.md`. Otherwise resolve each from the code (`.specify/docs/code-index.md`) and record it in a few lines. Do not research dependencies or technology choices, and do not dispatch research agents.
- Phase 1 needs no `research.md`, only that no NEEDS CLARIFICATION remains.
- Read budget for "Load context": `spec.md`, the constitution, `.specify/docs/code-index.md`, and only the code that the spec's `## Affected Code` or the index rows for the spec's areas point to. Find symbols with Grep and read the lines around them, not whole files. Stop reading once Technical Context is filled.
- If the index has no row for an area the spec touches, search for it, add the row to `.specify/docs/code-index.md` (full paths) and add the files to the spec's `## Affected Code`. If the spec has no `## Affected Code` section, write one from the index.
- Do not dispatch subagents in any phase.
- Load a `clutch-*` skill only for a constitution ID that applies, and read only its `SKILL.md`. For WEB-001, list the style guide sections (§) from the table in `clutch-ui-style`'s `SKILL.md`; do not open its `references/` here (implement and the completion review read them).
- After writing the plan and its design artifacts, run `.\.specify\tools\check-spec-artifacts.ps1 -Stage plan` and fix its ERROR lines before reporting completion. If errors remain after two runs, report them.
- State each fact in one file only: behaviour and rules stay in `spec.md`, fields and constraints go in `data-model.md`, API and UI shapes in `contracts/`, decisions in `research.md`. Elsewhere cite the ID or file.

{CORE_TEMPLATE}

---
description: "Create or update the feature specification from a natural language feature description."
strategy: wrap
---

## Clutch Rules

These take precedence over any conflicting instruction below.

- An "Out of scope:" statement in the description is optional. Do not ask for one. If present, record it in the spec's Out Of Scope section; if absent, write "None" there. Never guess exclusions.
- Specify nothing listed as out of scope, and no mechanism the description did not ask for (ARC-001).
- Apply "Settled decisions" in `.specify/docs/code-index.md` as assumptions.
- Fill `## Affected Code` from `.specify/docs/code-index.md`: the full path of each file or folder the feature changes or reuses, one line each saying why. Take paths from the index rows for the feature's areas; open no code here. Later commands start from this list instead of exploring.
- After writing `spec.md`, run `.\.specify\tools\check-spec-artifacts.ps1 -Stage spec` and fix its ERROR lines before reporting completion.
- Save every artefact the description includes (screenshot, mockup, image, HTML, sample data, log, or a file path to one) in `SPECIFY_FEATURE_DIRECTORY/references/`, so later commands still have it after the conversation is cleared. Copy a file from its path; write text content to a file. Give each a short descriptive kebab-case name, keeping its extension.
- Reference each saved artefact in `spec.md` by relative link (`references/<name>`, with `![...](...)` for images), next to the requirement or scenario it illustrates, and list them all under a `## References` section at the end with one line saying what each shows. Never describe an artefact in place of saving it.
- Images pasted into the chat have no file path. After creating the feature directory, run `.\.specify\tools\save-pasted-images.ps1 -Destination <SPECIFY_FEATURE_DIRECTORY>/references` (Claude Code only). It writes each pasted image as `pasted-NN.<ext>`. Look at each one, rename it to a descriptive name, and delete any that are not part of this feature.
- If an artefact still cannot be saved, tell the user the exact path to save it to, write the link in `spec.md` anyway, and list it as missing in the completion report.

{CORE_TEMPLATE}

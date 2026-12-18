# Clutch Spec Kit Extension

Clutch checks run by Spec Kit hooks. Registrations are in `.specify/extensions.yml`.

| Hook | Command | Does |
|---|---|---|
| `after_implement` (mandatory) | `speckit.clutch.seed-check` | After a schema change, runs `.specify/tools/test-seed-data.ps1` and fixes the seed script |
| `after_implement` (mandatory) | `speckit.clutch.roadmap-check` | Marks items in `specs/roadmap.md` and `specs/vulnerability-roadmap.md` that the feature completed |

Edit the files here. `.specify/extensions/clutch/` and the `speckit-clutch-*` skills are generated.

## After Editing This Extension

```powershell
specify extension add .specify/sources/extensions/clutch --dev --force
```

```powershell
.\.specify\tools\sync-agent-config.ps1 -From claude
```

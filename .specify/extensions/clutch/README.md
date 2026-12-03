# Clutch Spec Kit Extension

Clutch checks run by Spec Kit hooks. Registrations are in `.specify/extensions.yml`.

| Hook | Command | Does |
|---|---|---|
| `after_implement` (mandatory) | `speckit.clutch.seed-check` | After a schema change, runs `scripts/test-seed-data.ps1` and fixes the seed script |

Edit the files here. `.specify/extensions/clutch/` and the `speckit-clutch-*` skills are generated.

## After Editing This Extension

```powershell
specify extension add extensions/clutch --dev --force
```

```powershell
.\scripts\sync-agent-config.ps1 -From claude
```

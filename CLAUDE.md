# Clutch

Spec Kit workflow is mandatory. Outside Spec Kit commands, read `.specify/memory/constitution.md` before planning or reviewing changes. Constitutional violations are CRITICAL. Each constitution heading names the `clutch-*` skill that holds its detail.

The code is the source of truth. Use `docs/code-map.md` to find the file that answers a question instead of exploring the repository.

Path-scoped rules live in `.claude/rules/`.

The GitHub Copilot copies in `.github/` are kept in sync. After editing a `clutch-*` skill or a rule, run `.\scripts\sync-agent-config.ps1 -From claude`. Mirror any change to this file in `.github/copilot-instructions.md`.

Never edit `speckit-*` skills: they are generated. Change their Clutch rules in `presets/clutch/` and follow its README.

## Workspace operations

- Create, read, update and delete files inside this workspace without asking. Ask before touching anything outside it.
- Use the provided file tools. Use a script only when no tool can do the job, and say why before running it.

## Verifying a change

- Before every commit, run `node scripts/affected-tests.mjs --run` after the last change. It works out the builds, lint, unit, .NET and browser tests the change needs and records what it verified; the pre-commit hook refuses anything else (ENG-001). Never commit with `--no-verify` or `--waive` a step without the user's explicit approval for that commit.
- Install the hook once per clone: `node scripts/affected-tests.mjs --install-hook`.

# Clutch

Spec Kit workflow is mandatory. Outside Spec Kit commands, read `.specify/memory/constitution.md` before planning or reviewing changes. Constitutional violations are CRITICAL. Each constitution heading names the `clutch-*` skill that holds its detail.

The code is the source of truth. Use `.specify/docs/code-index.md` to find the file that answers a question instead of exploring the repository.

Path-scoped rules live in `.claude/rules/`.

The GitHub Copilot copies in `.github/` are kept in sync. After editing a `clutch-*` skill or a rule, run `.\.specify\tools\sync-agent-config.ps1 -From claude`. Mirror any change to this file in `.github/copilot-instructions.md`.

Never edit `speckit-*` skills: they are generated. Change their Clutch rules in `.specify/sources/presets/clutch/` and follow its README.

## Workspace operations

- Create, read, update and delete files inside this workspace without asking. Ask before touching anything outside it.
- Use the provided file tools. Use a script only when no tool can do the job, and say why before running it.

## Implementing a feature

- Tests first: for each task, write its tests and see them fail, then write the code (ENG-001).
- Tick a task `[X]` only when its code and every test file or scenario it names exist and have run, one task at a time, never in bulk. `.specify/tools/check-task-evidence.mjs` fails a ticked task whose named test file does not exist.
- Before reporting completion, compare every test named in `tasks.md` and the spec against the tests written, and report any missing one by name. Passing gates prove only the tests that exist.

## Verifying a change

- Before every commit, run `node scripts/affected-tests.mjs --run` after the last change. It works out the builds, lint, unit, .NET and browser tests the change needs and records what it verified; the pre-commit hook refuses anything else (ENG-001). A rerun repeats only what changes since each check passed can affect, so never run suites by hand after a small edit. It tests only the functionality changed; CI runs the full suites. Task ticks and validation notes made after a passing run do not need another: the hook checks them itself. Never commit with `--no-verify` or `--waive` a step without the user's explicit approval for that commit.
- Install the hook once per clone: `node scripts/affected-tests.mjs --install-hook`.
- Every test request (a prompt that ran tests, or a run outside one) is recorded once, append-only and hash-chained, in one file shared by all worktrees: its date, time, totals and token use, then each test suite's time, duration, outcome and test counts. `node scripts/test-metrics.mjs` summarises it and gives its path; `--verify` checks nothing written was changed. Never edit or delete that file.

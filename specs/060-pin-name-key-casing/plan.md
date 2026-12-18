# Implementation Plan: Pin Name Key Casing

**Branch**: `060-pin-name-key-casing` | **Date**: 2026-12-07 | **Spec**: [spec.md](spec.md)

## Summary

The server and the browser stop asking their platform how to raise a letter. Both look each character up in one committed table of the 1,448 characters the API on Windows raises today, and leave every other character as typed. A host or browser that learns new Unicode case pairs then changes nothing (FR-001, FR-003), and every stored key stays the same (FR-004).

## Technical Context

**Baseline**: The existing stack and settled decisions in the code (see `.specify/docs/code-index.md`).

**Feature-specific changes**:

- New shared table `src/clutch-web/src/lib/nameKeyCapitals.json`: a JSON array of `[code point, capital code point]` pairs, ascending, one per character the key raises. Constraints, enforced by tests: each code point appears once; the capital has the same UTF-16 length; no capital is itself raised (keying a key gives the key); none of the letters `nameKey.ts` leaves alone today appears (dotless i, long s, Unicode 16+ case pairs such as U+019B).
- The table is generated once from the current `NameKey.For` on Windows (the reference for FR-004). Generation evidence: 1,448 pairs, 0 differences from today's browser `nameKey` over every code point (checked 2026-12-07). The generator is not kept: the table is pinned, not regenerated.
- `NameKey.For` (server) looks each code point up in the table, embedded in `Clutch.API` as a resource linked from the clutch-web file (as the test project already links `*Samples.json`). No `ToUpperInvariant`, no culture or ICU casing.
- `nameKey` (browser) looks each code point up in the same table. `isLeftAlone`, `singleUpperOfIotaSubscript` and `toUpperCase` are removed; the rule they encoded is now in the table.
- No package, schema, endpoint or UI change. No migration or data fix (FR-004).

**Performance Goals**: Constitution defaults. Lookup is one dictionary read per character; the table adds about 18 KB raw to the web bundle.

**Constraints**: The key keeps its length and is stable (existing test). Shared samples unchanged; the `ƛ`/`Ƛ` sample stays `same: false`.

**Scale/Scope**: Two source files, one data file, one project file, their tests.

## Constitution Check

*GATE: Must pass before Phase 0 research. Re-check after Phase 1 design.*

| ID | Applies | How the plan complies | Gate / evidence | Status |
|----|---------|-----------------------|-----------------|--------|
| ARC-001 | Yes | Only the casing source changes; the settled rule and its callers are untouched. | Review | Pass |
| DOT-001 | Yes | `NameKey` stays in `Domain/Shared` on .NET 10 with no new dependency. | Build, `NameKeyTests` on Windows and on the Linux CI runner | Pass |
| ENG-001 | Yes | Tests first: table constraints and every-code-point parity on both sides, existing samples and stability test kept. | Test tasks, quality gates | Pass |
| SEC-004 | Yes | Server and browser apply the identical name rule to user input; the server still enforces it. | `NameKeyTests`, `nameKey.test.ts`, security review | Pass |
| WEB-001 | Yes | Library change only in `src/lib`; no UI, so no style guide sections. | Frontend gates (lint, type check, unit tests) | Pass |

N/A: DOT-002 (no query or schema change; stored keys unchanged), AUD-001 (no audit data), OPS-001 (no service, logging or migration change), SEC-001 (no endpoint or auth change), SEC-002 (no secrets), SEC-003 (no sensitive data), Perf & Observability (no new user action).

Post-design re-check: unchanged, all Pass.

## Project Structure

### Documentation (this feature)

```text
specs/060-pin-name-key-casing/
├── plan.md
├── quickstart.md
└── tasks.md             # /speckit-tasks output
```

No `research.md` (no open unknowns), `data-model.md` (no entity or schema) or `contracts/` (no API or UI shape).

### Source Code (files this feature touches)

```text
src/clutch-web/src/lib/nameKeyCapitals.json   # new: the pinned table
src/clutch-web/src/lib/nameKey.ts             # table lookup
src/clutch-web/src/lib/nameKey.test.ts        # table constraints, every-code-point check
src/Clutch.API/Clutch.API.csproj              # embed the table
src/Clutch.API/Domain/Shared/NameKey.cs       # table lookup
tests/Clutch.API.Tests/Unit/Shared/NameKeyTests.cs  # table constraints, every-code-point check
.specify/docs/code-index.md                              # add the table to the name-key row
```

**Structure Decision**: Existing layout. One deviation: the API build embeds a file from `src/clutch-web`, following the test project's existing link to the shared samples, so the rule has one copy.

## Complexity Tracking

None.

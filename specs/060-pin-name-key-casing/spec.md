# Feature Specification: Pin Name Key Casing

**Feature Branch**: `060-pin-name-key-casing`

**Created**: 2026-12-07

**Status**: Draft

**Input**: User description: "Pin the server's unique-name key (NameKey) so it gives the same result on every operating system and Unicode version. Today src/Clutch.API/Domain/Shared/NameKey.cs uses ToUpperInvariant, whose casing comes from the host: on Windows it does not know Unicode 16 capitals, so ƛ (U+019B) stays ƛ; on the Linux CI runner (ICU with Unicode 16+) it becomes Ƛ (U+A7DC), failing NameKeyTests.Name_key_agrees_with_the_shared_samples on the sample ƛ/Ƛ same=false in src/clutch-web/src/test/categoryNameSamples.json. The browser copy src/clutch-web/src/lib/nameKey.ts already pins the rule by leaving alone the lower-case letters whose capitals arrived in Unicode 16 or later. The server must apply the same pinned rule explicitly, upper-case letters new in Unicode 16+ must not clash with their lower-case forms on one host and not another, stored name keys must stay valid, and the shared samples must pass on Windows and Linux."

<!--
  Clutch override. Be concise: one line per requirement or scenario, no repetition across
  sections. Behaviour already implemented in the code is settled (see .specify/docs/code-index.md):
  record it as an assumption, never as NEEDS CLARIFICATION.
-->

## User Scenarios & Testing *(mandatory)*

### User Story 1 - Same Name Rule On Every Host (Priority: P1)

A user naming a category, mortgage, CSV file configuration or asset gets the same "already exists" decision whichever machine the API runs on, and the same one the browser shows before saving.

**Why this priority**: The uniqueness rule is only a rule if it does not change with the operating system; today the CI runner and the developer's machine disagree.

**Independent Test**: Run the shared name samples and the every-character key check on Windows and on Linux; both pass and agree.

**Acceptance Scenarios**:

1. **Given** the names `ƛ` and `Ƛ`, **When** their keys are compared on Windows or Linux, **Then** they never clash, as the browser already decides.
2. **Given** any single character, **When** its key is computed on Windows and on Linux, **Then** the two keys are identical.
3. **Given** the shared name samples, **When** the server and browser tests run on Windows and Linux, **Then** every sample passes.

---

### User Story 2 - Stored Names Keep Their Keys (Priority: P1)

Names already saved keep the key they were stored with, so no existing name starts clashing, and no duplicate slips past the unique check, after this change.

**Why this priority**: A key that changes under stored data would break the unique index the database enforces.

**Independent Test**: For every character, the pinned key equals the key the current Windows server produces.

**Acceptance Scenarios**:

1. **Given** a name stored before this change, **When** its key is computed again, **Then** it equals the stored key.

---

### Edge Cases

- A letter whose capital or small form is added in a Unicode version released after this change → it stays as typed in the key, on the server and in the browser.
- Dotless i (`ı`), long s (`ſ`) and the Greek letters with iota subscript keep their current behaviour.
- A key is never longer than its name, and keying a key gives the same key (current behaviour, kept).

## Requirements *(mandatory)*

### Functional Requirements

- **FR-001**: The server's name key MUST be the same for any name on every operating system and globalization library version the API or its tests run on.
- **FR-002**: The server MUST leave as typed every letter the browser's name key leaves alone, so the server and browser keys agree for every character.
- **FR-003**: A letter that is a case pair only from Unicode 16 or later MUST NOT be raised to upper case, on the server or in the browser, whatever Unicode version the host or browser knows.
- **FR-004**: For every character, the key MUST equal the key the server produces today on Windows, so stored keys stay valid with no data change.
- **FR-005**: The shared name samples MUST pass on Windows and Linux, and the existing per-character length and stability check MUST keep passing.

### Constitution Scope

- [ ] Stores, changes or deletes data (DOT-002, OPS-001 migrations)
- [ ] Creates or reads audit records (AUD-001)
- [x] Adds or changes endpoints, auth or input handling (SEC-001, SEC-004)
- [ ] Handles personal, payment or financial data (SEC-003)
- [ ] Changes UI in clutch-web (WEB-001, style guide)

Input handling: the unique-name rule applied to user-entered names changes only on hosts whose casing disagreed. No screen changes.

## Success Criteria *(mandatory)*

- **SC-001**: 100% of characters get the same key on Windows and on Linux.
- **SC-002**: 100% of shared name samples pass on the server and in the browser, on Windows and on Linux.
- **SC-003**: 0 stored names change key or start clashing.
- **SC-004**: The CI run's API tests pass on the Linux runner with no test skipped or relaxed.

## Out Of Scope

- None

## Assumptions

- The rule itself is settled (`NameKey.cs`, `nameKey.ts`, `.specify/docs/code-index.md`): two names clash exactly when they differ only by letter case, one character at a time, never one character becoming several; this feature only pins it.
- Stored keys were produced by the API on Windows, whose casing does not know Unicode 16 capitals; that is the reference behaviour (FR-004).
- Unicode never makes two existing characters a new case pair (its case-pair stability policy), so only characters assigned in Unicode 16 or later can change behaviour between hosts.
- The browser's own `toUpperCase` may also learn new case pairs in future browser versions; FR-003 covers the browser too.

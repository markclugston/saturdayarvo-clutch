# Feature Specification: Close Open Gaps

**Feature Branch**: `040-close-open-gaps`

**Created**: 2026-11-30

**Status**: Draft

**Input**: User description: "Fix all" — every item left unticked in specs/vulnerability-roadmap.md after feature 039: registration revealing which addresses have accounts; mortgage names checked for duplicates only on the server; CSV file configuration names compared differently by browser and server; and a missing or malformed reviewId or editId on the end-other-session operations not being named.

**Changed**: 2026-11-30, by the user: "put the signup button back. just say the account already exists if they try to create a new account using the already registered email. this is no different to google". It replaces the first version of User Story 1, which switched sign-up off by default.

## User Scenarios & Testing *(mandatory)*

### User Story 1 - Sign-Up Says When An Account Already Exists (Priority: P1)

Anyone can create an account. A person who uses an email address that already has one is told so on the Email field.

**Why this priority**: Today the person gets a vague failure and cannot tell what to correct.

**Independent Test**: Register an address, register it again and confirm the message on the Email field and that only one account exists.

**Acceptance Scenarios**:

1. **Given** the sign-in screen, **When** it is shown, **Then** it offers account creation.
2. **Given** a registered address, **When** someone registers it again, in any letter case, **Then** the Email field says an account with this email already exists and nothing is created.
3. **Given** a registered address and a password that breaks a rule, **When** registration is attempted, **Then** both the Email and Password fields say what is wrong.
4. **Given** a registered address, **When** sign-in fails for it, **Then** the message stays as non-specific as today.

---

### User Story 2 - Mortgage Names Checked Before Saving (Priority: P2)

A user saving a mortgage under a name another of their mortgages has is told on the Name field before anything is sent.

**Why this priority**: The server already refuses it; the browser check saves a round trip and closes a gap.

**Independent Test**: With a mortgage "Home", save another as "HOME" and confirm the field error with no request.

**Acceptance Scenarios**:

1. **Given** a mortgage "Home", **When** a user adds or renames another to "home", **Then** the Name field shows the duplicate error and nothing is sent.
2. **Given** a mortgage "Home", **When** the user saves it as "HOME", **Then** it is saved.
3. **Given** a mortgage "Strasse", **When** the user adds "Straße", **Then** it is saved.

---

### User Story 3 - Configuration Names Compared Alike (Priority: P2)

A CSV file configuration name is refused as taken only when it differs from a visible configuration's name by letter case alone, the same in the browser, on the server and in storage.

**Why this priority**: Only unusual spellings are affected.

**Independent Test**: With a configuration "Strasse", save "Straße" and confirm it is accepted; save "STRASSE" and confirm the field error with no request.

**Acceptance Scenarios**:

1. **Given** a configuration "Strasse", **When** a user saves "Straße", **Then** it is accepted.
2. **Given** the system configuration "Bankwest", **When** a user saves "BANKWEST", **Then** the Configuration Name field shows the duplicate error and nothing is sent.
3. **Given** existing mortgages and configurations, **When** the system is upgraded, **Then** every one keeps its name and values.

---

### User Story 4 - Missing Target Ids Are Named (Priority: P3)

A caller ending another session's import or asset edit without a usable id is told which value is wrong.

**Why this priority**: The UI always sends a valid id, so only direct callers are affected.

**Independent Test**: Call each operation with no id and a malformed one; confirm a 400 naming the value.

**Acceptance Scenarios**:

1. **Given** the end-other-import operation, **When** `reviewId` is missing, empty, malformed or all zeros, **Then** the 400 names `reviewId` and keeps its target-required code, and nothing changes.
2. **Given** the end-other-asset-edit operation, **When** `editId` is any of the same, **Then** the 400 names `editId` and keeps its code, and nothing changes.

### Edge Cases

- Two registrations of one address at the same time → one account; the others are told it exists.
- Registration attempts for an existing address → counted by the registration rate limit.
- Any other reason an account cannot be created → today's general message.
- A mortgage name saved elsewhere meanwhile → the server's error shows on the Name field.
- Names differing only by surrounding white space → compared trimmed, the same on both sides.

## Requirements *(mandatory)*

### Functional Requirements

- **FR-001**: The sign-in screen MUST offer account creation, with no setting that hides it.
- **FR-002**: Registering an address that has an account, ignoring letter case, MUST be refused with "An account with this email already exists." naming `email`, creating nothing.
- **FR-003**: That message MUST appear alongside any other failing field in the same response, and on the Email field.
- **FR-004**: Simultaneous registrations of one address MUST create one account and give the others the same refusal.
- **FR-005**: Sign-in failures MUST remain non-specific, and the registration rate limit MUST be unchanged.
- **FR-006**: Mortgage names (per owner) and CSV file configuration names (among those a user can see) MUST be duplicates exactly when they differ only by letter case, with the rule used for category names, in the browser, on the server and in storage.
- **FR-007**: Existing mortgages and configurations MUST be kept unchanged.
- **FR-008**: The mortgage form MUST show the server's duplicate message on the Name field before sending.
- **FR-009**: The browser MUST judge blank, length and duplicate name rules on the name trimmed as the server trims it.
- **FR-010**: A missing or unusable `reviewId` or `editId` on the end-other-session operations MUST be named in the 400, alongside the existing code.
- **FR-011**: No new message MAY disclose implementation details.

### Constitution Scope

- [x] Stores, changes or deletes data (DOT-002, OPS-001 migrations)
- [ ] Creates or reads audit records (AUD-001)
- [x] Adds or changes endpoints, auth or input handling (SEC-001, SEC-004)
- [x] Handles personal, payment or financial data (SEC-003)
- [x] Changes UI in clutch-web (WEB-001, style guide)

## Success Criteria *(mandatory)*

- **SC-001**: 100% of attempts to register an existing address name the Email field with that reason.
- **SC-002**: Every rule in stories 2 and 3 is verified by at least one automated test on both sides, with no request sent for refused input.
- **SC-003**: 100% of unusable target ids in story 4 are named in the response.

## Out Of Scope

- None

## Assumptions

- Telling a person that an address is registered is the user's decision (2026-11-30). It replaces feature 038's FR-008 and SC-005 on not revealing registered addresses, and lets anyone learn whether an address has an account, within the registration rate limit.
- That message is a user-approved exception to the constitution's SEC-003 and SEC-004, recorded in [plan.md](plan.md) (Complexity Tracking).
- Only the server can know an address is registered, so this one rule has no check before sending.
- The letter-case-only name rule was chosen by the user on 2026-11-30.
- Duplicate messages, ProblemDetails handling and shared parity samples follow the existing code; settled.

# Feature Specification: Limit Request Abuse

**Feature Branch**: `037-limit-request-abuse`

**Created**: 2026-11-29

**Status**: Draft

**Input**: User description: "Fix all vulnerabilities in the vulnerability roadmap" — the three open items in `specs/vulnerability-roadmap.md`: (1) Medium: no request-rate limiting on sign-in and registration, only the per-account lockout (5 failures, 15 minutes), so an attacker can spray passwords across many accounts, create accounts without limit and lock out any known email address. (2) Low: JSON bodies on the account, category, available balance, admin import limit, import confirm and security endpoints have no size limit below the server's 30 MB default, so oversized bodies are read and deserialized before validation. (3) Low: the import upload reads the whole multipart body (up to 30 MB) before the account check, the file size limit and the per-user attempt limit run, so a rate-limited user can still make the server receive and buffer full uploads.

## User Scenarios & Testing *(mandatory)*

### User Story 1 - Throttle Sign-In And Registration (Priority: P1)

A person signing in or registering normally is never held up, while one source sending many sign-in or registration requests is refused for a short time with a clear message.

**Why this priority**: It closes the only Medium item: password spraying, unlimited account creation and mass lockout of known email addresses.

**Independent Test**: Send sign-in and registration requests from one source beyond the limit, and check that further requests are refused until the window passes, while another source is unaffected.

**Acceptance Scenarios**:

1. **Given** a source under the sign-in limit, **When** it signs in with correct details, **Then** sign-in succeeds as today.
2. **Given** a source that has reached the sign-in limit, **When** it sends another sign-in request, with any email address, **Then** the request is refused as too many requests, the account's password is not checked and no failed attempt is counted against the account.
3. **Given** a source that has reached the registration limit, **When** it sends another registration request, **Then** it is refused as too many requests and no account is created.
4. **Given** a refused source, **When** the limit window has passed, **Then** its requests are handled normally again.
5. **Given** a refused request, **When** the sign-in screen shows the response, **Then** the person sees a message saying there have been too many attempts and to try again later.

---

### User Story 2 - Reject Oversized Request Bodies Early (Priority: P2)

A body far larger than any valid request to an account, category, available balance, import limit, import confirm or security endpoint is rejected as too large before it is read in full or interpreted.

**Why this priority**: Low severity; it reduces the work an authenticated or anonymous caller can force on the server.

**Independent Test**: Send each listed endpoint a body just over its limit, with and without a declared length, and check it is rejected as too large and nothing changes; send a valid body and check it still succeeds.

**Acceptance Scenarios**:

1. **Given** any listed endpoint, **When** a body over its limit is sent, **Then** it is rejected as too large and nothing is saved.
2. **Given** a body whose length is not declared in advance, **When** more than the limit has arrived, **Then** reading stops and the request is rejected as too large.
3. **Given** the largest valid request each endpoint accepts, **When** it is sent, **Then** it succeeds as today.

---

### User Story 3 - Check Import Uploads Before Receiving Them (Priority: P3)

An import upload is refused before its file is received when the account is not the caller's, the caller has reached their import attempt limit, or the declared upload is larger than the configured file size limit allows.

**Why this priority**: Low severity; refused uploads should cost the server nothing beyond the request headers.

**Independent Test**: Send uploads for another user's account, after reaching the attempt limit, and with a declared size over the limit, and check each is refused before the file is read; send a valid upload and check it still creates a review.

**Acceptance Scenarios**:

1. **Given** an account the caller does not own, **When** an upload is sent, **Then** it is refused with the existing account-not-found response and the file is not read.
2. **Given** a caller at their import attempt limit, **When** an upload is sent, **Then** it is refused with the existing rate-limit response and audit event, and the file is not read.
3. **Given** an upload whose declared size is over the configured file size limit plus the allowance for its form fields, **When** it is sent, **Then** it is refused with the existing file-too-large response and audit event, and the file is not read.
4. **Given** an upload whose size is not declared, **When** more than that allowance has arrived, **Then** reading stops and it is refused with the existing file-too-large response.
5. **Given** a valid upload within every limit, **When** it is sent, **Then** a review is created as today and the attempt is counted once.

### Edge Cases

- Requests from many sources against one email address → each source is limited separately; the existing per-account lockout still applies unchanged.
- A sign-in or registration request with an oversized body → rejected as too large, before any password check.
- A source refused at sign-in → can still read the anti-forgery token and its session, and can still sign out.
- Requests without a known source address → share one limit, so they cannot escape limiting.
- An upload whose declared size is within the allowance but whose file is over the configured limit → the existing file-too-large response, as today.
- An upload refused for account ownership → not counted as an attempt, as today. One refused for rate limit or size → audited, as today.
- An upload request that is not multipart, has no file or has an invalid configuration selection → the existing invalid request response, now after the attempt is counted, since the attempt check moves before the body is read.
- A body exactly at a limit → accepted.

## Requirements *(mandatory)*

### Functional Requirements

- **FR-001**: The system MUST limit sign-in requests per source address within a fixed time window, refusing any beyond the limit as too many requests (429), with a message to try again later and an indication of when.
- **FR-002**: The system MUST limit registration requests per source address within a fixed time window in the same way, separately from sign-in.
- **FR-003**: A refused sign-in MUST NOT check the password, count a failed attempt against any account or reveal whether the email address has an account. A refused registration MUST NOT create an account.
- **FR-004**: The existing per-account lockout (5 failures, 15 minutes) MUST be unchanged.
- **FR-005**: Each refusal MUST be recorded in metrics by endpoint, and logged without the email address, password or any request body content.
- **FR-006**: The account, category, available balance, admin import limit, import confirm, sign-in and registration endpoints that accept a JSON body MUST reject any body larger than a per-area limit, sized well above their largest valid request, as too large (413), before reading it in full or interpreting it, whether or not its length is declared.
- **FR-007**: The import upload MUST check, in this order and before reading any of the body, that the caller owns the account, that the caller is under their import attempt limit, and that any declared upload size is within the configured file size limit plus a fixed allowance for the form fields; each refusal MUST use the existing response, audit event and attempt counting.
- **FR-008**: The import upload MUST stop reading and refuse with the existing file-too-large response once more than the configured file size limit plus that allowance has arrived.
- **FR-009**: An import upload that reaches the attempt check MUST count exactly one attempt and otherwise behave as today.
- **FR-010**: No refusal MUST disclose implementation details (SEC-004); responses use the existing error format.

### Constitution Scope

Tick each that applies, so plan can pick requirement IDs without rereading the spec:

- [ ] Stores, changes or deletes data (DOT-002, OPS-001 migrations)
- [x] Creates or reads audit records (AUD-001)
- [x] Adds or changes endpoints, auth or input handling (SEC-001, SEC-004)
- [x] Handles personal, payment or financial data (SEC-003)
- [ ] Changes UI in clutch-web (WEB-001, style guide)

## Success Criteria *(mandatory)*

- **SC-001**: A single source cannot make more sign-in or registration attempts than the configured limit in any window; every request beyond it is refused.
- **SC-002**: Normal use (a handful of sign-ins or one registration) is never refused.
- **SC-003**: No refused sign-in changes any account's failed-attempt count.
- **SC-004**: Every listed endpoint rejects 100% of bodies over its limit, declared or not, and accepts its largest valid request.
- **SC-005**: Every import upload refused for ownership, attempt limit or declared size is refused without its file being read.

## Out Of Scope

- None

## Assumptions

- "Source" is the client network address the server sees; no proxy forwarding is configured today (`src/Clutch.API/Program.cs`), so none is added.
- Limit defaults are set in code and chosen in the plan. Server settings can raise them so automated test runs, which send every request from one address, are not refused. An administrator screen for them was not asked for (ARC-001).
- The sign-in screen already shows a refused request's message (`src/clutch-web/src/features/auth/AuthPage.tsx`), so no UI change is needed.
- Existing body limits for mortgages, assets and preferences, the per-account lockout, import attempt limits, audit events and error format are settled (`.specify/docs/code-index.md`).
- Rate limiting is in memory per server instance, matching a single-instance deployment; shared limiting across instances was not asked for.
- Adding the authenticated endpoints' body limits does not change any valid request: each endpoint's largest valid body is far below its limit.

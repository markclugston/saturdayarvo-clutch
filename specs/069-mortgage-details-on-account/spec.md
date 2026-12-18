# Feature Specification: Mortgage Details On The Account Screen

**Feature Branch**: `069-mortgage-details-on-account`

**Created**: 2026-12-11

**Status**: Draft

**Input**: User description: "1. remove the mortgage details group and the add mortgage tabs from the mortgages dashboard 2. add that to the accounts screen in between the transactions group and the account description group. remove the name and the mortgage account drop down as both can be inferred from the account it now sits on. 3. move the saved data for the mortgage to the account table and entities. see screen shots for clarify."

## User Scenarios & Testing *(mandatory)*

### User Story 1 - Edit mortgage details on the account (Priority: P1)

A user opens an account and edits its mortgage details (Opening Balance, Disbursal Date, Duration, Payment Frequency, Interest Rates) in a Mortgage Details group placed between the account description group and the transactions group, then saves.

![Details group without Name and Mortgage Account](references/mortgage-details-group-remove-name-and-account.png)

**Why this priority**: The mortgage terms need a place to be entered once the dashboard no longer holds them.

**Independent Test**: Open an account, enter mortgage details, save, reload the account and see the same values.

**Acceptance Scenarios**:

1. **Given** an account, **When** the user opens it, **Then** the Mortgage Details group shows between the account description group and the transactions group.
2. **Given** the Mortgage Details group, **When** it shows, **Then** it has no Name field and no Mortgage Account drop-down.
3. **Given** valid mortgage details, **When** the user saves, **Then** they are stored on that account and shown again after reload.
4. **Given** the group, **When** the user opens Interest Rates, **Then** they can add, edit and delete the account's interest rate changes as today.
5. **Given** the group, **When** the user looks at it, **Then** Interest Rates and Save sit together on the line with Payment Frequency; there is no Cancel button, no Remove button and no Current Interest Rate display.

---

### User Story 2 - Mortgages dashboard shows only the schedule (Priority: P1)

The Mortgages dashboard tab no longer shows the mortgage tabs (one per mortgage plus Add Mortgage) or the Details group; it shows one Amortization Schedule card for each account whose mortgage details are complete, titled "<account name> Amortization Schedule".

![Mortgages dashboard with the tabs and Details group removed](references/mortgages-dashboard-remove-details-and-tabs.png)

**Why this priority**: Without it the details exist in two places.

**Independent Test**: With two accounts holding complete mortgage details, open the Mortgages dashboard tab and see two titled Amortization Schedule cards, both fully on screen, with no mortgage tabs and no Details group.

**Acceptance Scenarios**:

1. **Given** the Mortgages dashboard tab, **When** it shows, **Then** there are no mortgage tabs, no Add Mortgage tab and no Details group.
2. **Given** two accounts with complete mortgage details, **When** the Mortgages tab shows, **Then** it shows one Amortization Schedule card per account, each using that account's details and transactions.
3. **Given** an account named "Owner Occupier" with complete mortgage details, **When** its card shows, **Then** the card title is "Owner Occupier Amortization Schedule".
4. **Given** an account missing any of Opening Balance, Disbursal Date, Duration, Payment Frequency or an interest rate, **When** the Mortgages tab shows, **Then** that account has no card.
5. **Given** no account has complete mortgage details, **When** the Mortgages tab shows, **Then** it shows an empty state saying mortgages are set up on an account.
6. **Given** two cards showing the Burndown view, **When** the Mortgages tab shows, **Then** each chart keeps its standard size and the cards stack, scrolling the page if needed.
7. **Given** the user switches one card between Burndown and Schedule, **When** the view changes, **Then** every card shows the chosen view (the saved view preference stays a single setting).
8. **Given** the cards show the Schedule view, **When** the Mortgages tab shows, **Then** each card takes the height its schedule needs, pushing the cards below it down, and the page scrolls as the list standard sets out.

---

### User Story 3 - Existing mortgages carried over to their accounts (Priority: P1)

The mortgage data already saved (values and interest rate changes) moves onto the account it was linked to, so nothing the user entered is lost.

**Why this priority**: The data move is part of the request and must not lose saved mortgages.

**Independent Test**: With a mortgage linked to an account before the change, open that account after it and see the same mortgage values and interest rate changes.

**Acceptance Scenarios**:

1. **Given** a mortgage linked to an account, **When** the change is applied, **Then** that account holds its Opening Balance, Disbursal Date, Duration, Payment Frequency and interest rate changes.
2. **Given** a mortgage with no linked account, **When** the change is applied, **Then** it is discarded.
3. **Given** two or more mortgages linked to the same account, **When** the change is applied, **Then** the earliest created moves to the account and the others are discarded.

---

## Edge Cases

- An account that isn't a mortgage → shows the empty Mortgage Details group; it has no schedule card.
- Discarded mortgages at upgrade → the upgrade's audit entry names each discarded mortgage, so the loss is traceable.
- Disbursal Date while interest rate changes exist → stays locked with the existing hint, as today.
- Version conflict (edited elsewhere) → the existing version check and reload behaviour apply.
- Account deleted → its mortgage details and interest rate changes go with it.
- Mortgage edits unsaved when leaving the account screen → the existing unsaved-changes warning applies.

## Requirements *(mandatory)*

### Functional Requirements

- **FR-001**: The Mortgages dashboard tab MUST NOT show mortgage tabs, the Add Mortgage tab or the Details group.
- **FR-002**: The Mortgages dashboard tab MUST show one Amortization Schedule card for each of the user's accounts whose mortgage details are complete: Opening Balance, Disbursal Date, Duration, Payment Frequency and at least one interest rate.
- **FR-002a**: Each card's title MUST be the account name followed by "Amortization Schedule".
- **FR-002b**: In the Burndown view, each chart keeps its standard size and cards stack down the page (the user withdrew the two-on-one-screen requirement on 2026-12-11). In the Schedule view, each card MUST take the height its schedule needs and push the cards below it down, following the list standard.
- **FR-002c**: With no complete mortgage account, the tab MUST show an empty state pointing the user to the account screen.
- **FR-003**: The account screen MUST show a Mortgage Details group on every account, between the account description group and the transactions group.
- **FR-003a**: Withdrawn (2026-12-11): the group has no Remove mortgage details button; details are cleared only by deleting the account.
- **FR-004**: The group MUST hold Opening Balance, Disbursal Date, Duration, Payment Frequency and, on that line, the Interest Rates button (black) and Save; there is no Cancel button and no Current Interest Rate display, and the same validation as today.
- **FR-005**: The group MUST NOT have a Name field or a Mortgage Account drop-down; the account's description names the mortgage and the account it sits on is its account.
- **FR-006**: Mortgage details and interest rate changes MUST be stored with the account, not as a separate mortgage record.
- **FR-007**: Existing mortgage data MUST be moved to its linked account without loss of values or interest rate changes. Mortgages with no account MUST be discarded; where several share an account, only the earliest created MUST be kept.
- **FR-008**: Mortgage details MUST be readable and changeable only by the account's owner.
- **FR-009**: Saving or removing mortgage details MUST be audited as mortgage changes are today.

### Key Entities

- **Account**: gains optional mortgage details — Opening Balance, Disbursal Date, Duration, Payment Frequency — and a version for conflict checks.
- **Interest Rate Change**: belongs to an account instead of a mortgage; new rate and effective date.
- **Mortgage**: no longer a separate record; its name is the account description and its account is the account itself.

### Constitution Scope

- [x] Stores, changes or deletes data (DOT-002, OPS-001 migrations)
- [x] Creates or reads audit records (AUD-001)
- [x] Adds or changes endpoints, auth or input handling (SEC-001, SEC-004)
- [x] Handles personal, payment or financial data (SEC-003)
- [x] Changes UI in clutch-web (WEB-001, style guide)

## Success Criteria *(mandatory)*

- **SC-001**: 100% of mortgages kept by the upgrade (one per linked account) show the same values and interest rate changes on that account after it.
- **SC-005**: Withdrawn (2026-12-11): the Burndown chart keeps its standard size; two cards need not fit one screen.
- **SC-002**: A user can enter and save an account's mortgage details from the account screen without visiting the dashboard.
- **SC-003**: The Mortgages dashboard tab shows the same Amortization Schedule figures for an account before and after the change.
- **SC-004**: No screen asks the user for a mortgage name or a mortgage account.

## Out Of Scope

- None

## Assumptions

- Field validation, the Interest Rates dialog, the disbursal date lock and Current Interest Rate behave as in `src/clutch-web/src/features/mortgages/LoanDetailsForm.tsx` and `src/Clutch.API/Domain/Mortgages/MortgageValidator.cs`.
- Concurrent edits use the version check in `src/Clutch.API/Application/Mortgages/MortgageService.cs` (settled default).
- Ownership, error format and audit storage follow the existing code (settled decisions in `.specify/docs/code-index.md`).
- The Mortgage Details group keeps its "Details" heading style from the screenshot; the saved Burndown/Schedule view preference stays one setting for all cards.
- "Account name" is the account's description, the only name an account has.
- "Your current screen" is the user's primary display, 1920 × 1080 at 100% scaling, read from the machine on 2026-12-11.
- Cards are ordered by account name.

## Clarifications

### Session 2026-12-11

- Q: Which accounts show the Mortgage Details group? → A: Every account; saving makes it a mortgage account; details are cleared only by deleting the account.
- Q: How does the Mortgages tab show several mortgage accounts? → A: One Amortization Schedule card per account whose mortgage details are complete (Opening Balance, Disbursal Date, Duration, Payment Frequency, interest rate), titled "<account name> Amortization Schedule"; two must fit on the user's screen without a vertical scrollbar.
- Q: What happens to mortgages with no account, or sharing an account? → A: Discard unlinked mortgages; where two share an account, the first created stays.
- Q: Must two cards fit on screen in the Schedule view too? → A: No. In the Schedule view each list takes the space it needs and pushes the schedules below it down; in the Burndown view two cards must show on the screen without a vertical scrollbar (2026-12-11, during /speckit-plan).
- Account deletion today unlinks mortgages (`AccountService.DeleteAsync`); once details live on the account they are deleted with it.

## References

- [references/mortgages-dashboard-remove-details-and-tabs.png](references/mortgages-dashboard-remove-details-and-tabs.png) — Mortgages dashboard tab with the mortgage tabs, Add Mortgage tab and Details group crossed out; the Amortization Schedule stays.
- [references/mortgage-details-group-remove-name-and-account.png](references/mortgage-details-group-remove-name-and-account.png) — The Details group as it moves to the account screen, with the Name field and Mortgage Account drop-down crossed out.

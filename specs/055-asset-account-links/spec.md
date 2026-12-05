# Feature Specification: Asset Account Links

**Feature Branch**: `055-asset-account-links`

**Created**: 2026-12-06

**Status**: Draft

**Input**: User description: "on the edit assets screen, create the ability to link accounts for the purpose on identifying incomes and expenses for this asset. use the attached image of how the screen should change. the drop down lists are to show the accounts by name. in alphabetical order. out of scope: showing a net assessment of the asset. e.g. is it in profit or loss."

## User Scenarios & Testing *(mandatory)*

### User Story 1 - Link An Income Account And Descriptions (Priority: P1)

On Edit Asset, the user selects the account that receives the asset's income and adds the descriptions that identify income transactions, then saves.

**Why this priority**: It delivers the Cash Flow Rules section and the income half of the rules.

**Independent Test**: Choose an income account, add descriptions, save, reopen the asset and see the same values.

**Acceptance Scenarios**:

1. **Given** an asset with no rules, **When** Edit Asset opens, **Then** Cash Flow Rules shows with no income account and no descriptions.
2. **Given** accounts exist, **When** the Income Account list is opened, **Then** accounts show by name with currency code, in alphabetical order.
3. **Given** the description box, **When** the user types a description and presses Enter, **Then** it appears as a removable tag and the box clears.
4. **Given** tags exist, **When** the user removes one and saves, **Then** it is gone when the asset is reopened.
5. **Given** changed rules, **When** the user cancels, **Then** the stored rules are unchanged.

---

### User Story 2 - Link An Expense Account (Priority: P2)

The user selects the account used for the asset's expenses and loan repayments, then saves.

**Why this priority**: Completes the rules; it is independent of income.

**Independent Test**: Choose an expense account, save, reopen the asset and see it selected.

**Acceptance Scenarios**:

1. **Given** Edit Asset, **When** the Expense Account list is opened, **Then** it lists accounts the same way as Income Account.
2. **Given** an expense account is selected, **When** the section shows, **Then** a note says all repayments or transfers to this account are treated as expenses for this asset.
3. **Given** a linked account, **When** the user selects the empty option and saves, **Then** the link is removed.

### Edge Cases

- No accounts exist → both lists offer only the empty option; the asset still saves.
- The accounts cannot be loaded → an error shows in the section; saving other fields does not change stored links.
- A linked account is deleted → the asset's link is cleared; the asset and its descriptions are kept.
- A linked account is renamed → the lists show the new name.
- The same account is chosen for income and expense, or by several assets → allowed.
- A linked account's currency differs from the asset's → allowed.
- A blank description → no tag is added.
- A description already in the list (ignoring letter case) → not added; a message says why.
- A description over 100 characters, a 21st description, or one containing a card or labelled account number → rejected with a message.
- Descriptions without an income account, or an account without descriptions → both save.
- A linked account that is not the user's or no longer exists at save → rejected, naming the field.

## Requirements *(mandatory)*

### Functional Requirements

- **FR-001**: Edit Asset MUST show a "Cash Flow Rules" section between the name/description card and Valuations, laid out as the reference image: Income and Expenses panels with their headings, icons and helper text.
- **FR-002**: Users MUST be able to select, change and clear one Income Account and one Expense Account per asset; both are optional.
- **FR-003**: Both lists MUST show all of the user's accounts, whatever their currency, as "Name (Currency Code)", ordered alphabetically by name ignoring letter case.
- **FR-004**: Users MUST be able to add and remove Income Descriptions shown as tags.
- **FR-005**: A description MUST be trimmed, 1–100 characters, unique within the asset ignoring letter case, and free of card and labelled account numbers; an asset holds at most 20.
- **FR-006**: The section MUST show the image's explanatory text, including the information note under Expense Account and an information control beside "Income Description(s)" saying a transaction matches when its description contains any entry, ignoring letter case.
- **FR-007**: Rule changes MUST be stored only when the asset is saved, and discarded on Cancel.
- **FR-008**: The server MUST validate the rules and reject an account the user does not own, naming each failing field.
- **FR-009**: Rule changes MUST be recorded in the asset's audit entry.
- **FR-010**: Deleting an account MUST clear any asset links to it.
- **FR-011**: The section MUST be usable by keyboard and screen reader, in both themes and on narrow screens (panels stack).

### Key Entities

- **Asset Cash Flow Rules**: Per asset: optional income account, optional expense account, and up to 20 income descriptions.

### Constitution Scope

- [x] Stores, changes or deletes data (DOT-002, OPS-001 migrations)
- [x] Creates or reads audit records (AUD-001)
- [x] Adds or changes endpoints, auth or input handling (SEC-001, SEC-004)
- [x] Handles personal, payment or financial data (SEC-003)
- [x] Changes UI in clutch-web (WEB-001, style guide)

## Success Criteria *(mandatory)*

- **SC-001**: A user can set both accounts and four descriptions and save in under 1 minute.
- **SC-002**: 100% of saved rules show unchanged when the asset is reopened.
- **SC-003**: Every account the lists offer appears once, in alphabetical order.
- **SC-004**: No asset ever refers to a deleted account or another user's account.

## Out Of Scope

- Showing a net assessment of the asset, e.g. whether it is in profit or loss.

## Assumptions

- This feature stores the rules only; it does not list, total or tag the matching transactions. The helper text states how the rules are to be read.
- The section appears on Edit Asset only, not Add Asset, and not for the system Savings asset.
- The image governs the new section; Valuations and buttons keep their existing behaviour and styles (list standard).
- Ownership, edit leases, error format, audit storage and metrics follow the existing asset behaviour (`src/Clutch.API/Application/Assets/`).
- The financial identifier rule is the existing one (`src/Clutch.API/Domain/Accounts/AccountDescriptionValidator.cs`).
- The account delete behaviour extends `AccountService.DeleteAsync`, as mortgages are unlinked today.

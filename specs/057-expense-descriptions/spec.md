# Feature Specification: Expense Descriptions

**Feature Branch**: `057-expense-descriptions`

**Created**: 2026-12-06

**Status**: Draft

**Input**: User description: "update assets, expenses to allow entering transaction descriptions just like on the incomes side.  there should be no difference in the behavior between the income and expenses side."

## User Scenarios & Testing *(mandatory)*

### User Story 1 - Expense Accounts With Their Own Descriptions (Priority: P1)

On Edit Asset, the user gives each linked expense account its own list of up to 5 expense descriptions, added and removed exactly as income descriptions are, then saves.

**Why this priority**: It is the whole change: expenses gain the descriptions income already has.

**Independent Test**: Link two expense accounts with different descriptions, save, reopen the asset and see each account with its own descriptions.

**Acceptance Scenarios**:

1. **Given** an asset with one expense account, **When** the user adds a description to it, **Then** it appears as a tag under that account only.
2. **Given** two expense accounts with descriptions, **When** the user saves and reopens the asset, **Then** each account shows exactly its own descriptions, in the order they were added.
3. **Given** an expense account with 5 descriptions, **When** the user tries to add a sixth, **Then** it is not added and a message says 5 is the most per account.
4. **Given** an expense account with a description, **When** the user removes it and saves, **Then** it is gone when the asset is reopened.
5. **Given** changed expense descriptions, **When** the user cancels, **Then** the stored rules are unchanged.
6. **Given** an expense account entry, **When** the user removes the entry and saves, **Then** the account and its descriptions are gone when the asset is reopened.

---

### User Story 2 - Income And Expenses Behave The Same (Priority: P2)

The user finds the expense side of Cash Flow Rules identical in behaviour to the income side: same controls, limits, validation messages, ordering and saving.

**Why this priority**: The user requires no behavioural difference between the two sides.

**Independent Test**: Run the same description actions (add, duplicate, too long, sixth, remove, change account) on an income account and an expense account and compare outcomes.

**Acceptance Scenarios**:

1. **Given** the same invalid description (empty, over 100 characters, a repeat ignoring letter case, a card or labelled account number), **When** entered under an income account and under an expense account, **Then** both sides reject it with the same message.
2. **Given** the same description under an income account and an expense account, **When** the user saves, **Then** both are stored.
3. **Given** expense accounts are linked, **When** the section shows, **Then** the note says repayments or transfers to these accounts are treated as expenses, except if a description is provided, in which case only matching transactions are.

### Edge Cases

- The same description under two different expense accounts → allowed; uniqueness (ignoring letter case) is within one account.
- An expense account with no descriptions → saves.
- The account on an expense entry with descriptions is changed → the descriptions stay with the entry, now under the new account.
- A linked expense account is deleted → the entry is removed from every asset, with its descriptions; other entries are kept.
- More than 5 descriptions for an expense account, or an invalid description → rejected by the server, naming the field.
- Existing assets → their expense accounts have no descriptions; nothing is carried over.

## Requirements *(mandatory)*

### Functional Requirements

- **FR-001**: Each expense account on Edit Asset MUST have its own list of expense descriptions, added and removed as tags under that account.
- **FR-002**: An expense account MUST hold at most 5 descriptions; each MUST be trimmed, 1–100 characters, unique within that account ignoring letter case, and free of card and labelled account numbers.
- **FR-003**: Expense descriptions MUST keep the order in which they were added, and be stored only when the asset is saved and discarded on Cancel.
- **FR-004**: The server MUST validate every rule in FR-002 and account ownership, naming each failing field; the UI MUST apply the same rules with the same messages.
- **FR-005**: Expense description changes MUST be recorded in the asset's audit entry.
- **FR-006**: Deleting an expense account MUST remove it, with its descriptions, from every asset.
- **FR-007**: The expense side MUST have no difference in behaviour, limits, validation, messages, layout or accessibility from the income side, other than the heading, helper text and the repayments-and-transfers note that name expenses.
- **FR-008**: The section MUST stay usable by keyboard and screen reader, in both themes and on narrow screens.
- **FR-009**: The expense note MUST read: "All repayments or transfers to these accounts will automatically be treated as expenses for this asset, except if a description is provided. Then only matching transactions will be treated as expenses." It replaces the current note wherever it shows.

### Key Entities *(include if feature involves data)*

- **Asset Expense Account**: An account linked to an asset for expenses and loan repayments, in order, now with its own ordered list of up to 5 expense descriptions.
- **Expense Description**: Text identifying expense transactions for one asset expense account.

### Constitution Scope

Tick each that applies, so plan can pick requirement IDs without rereading the spec:

- [x] Stores, changes or deletes data (DOT-002, OPS-001 migrations)
- [x] Creates or reads audit records (AUD-001)
- [x] Adds or changes endpoints, auth or input handling (SEC-001, SEC-004)
- [x] Handles personal, payment or financial data (SEC-003)
- [x] Changes UI in clutch-web (WEB-001, style guide)

## Success Criteria *(mandatory)*

- **SC-001**: A user can add 2 expense descriptions to each of 2 expense accounts and save in under 2 minutes.
- **SC-002**: 100% of saved expense descriptions show unchanged, each under its own account, when the asset is reopened.
- **SC-003**: Every description action gives the same outcome and message on the expense side as on the income side.
- **SC-004**: No expense account holds more than 5 descriptions, and none refers to a deleted or another user's account.

## Out Of Scope

- None

## Assumptions

- This builds on 056 Asset Multiple Accounts (`src/clutch-web/src/features/assets/CashFlowRules.tsx`, `assetCashFlowRules.ts`, `src/Clutch.API/Domain/Assets/AssetIncomeAccountDescription.cs`, `AssetValidator`): income descriptions are the reference and every rule not stated here is theirs.
- "Assets screen" means Edit Asset, where the Cash Flow Rules section is; Add Asset and the system Savings asset are unchanged.
- Ownership, edit leases, error format, audit storage and metrics follow the existing asset behaviour (`src/Clutch.API/Application/Assets/`).
- Account delete extends the existing unlinking in `AccountService.DeleteAsync`.
- The feature stores the descriptions and changes the note's wording only; it does not list, total or tag matching transactions.
- "If a description is provided" applies per expense account: an account with no descriptions treats all its repayments and transfers as expenses; one with descriptions treats only matching ones, using the same matching help as income (`MATCHING_HELP` in `CashFlowRules.tsx`).

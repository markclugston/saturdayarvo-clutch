# Feature Specification: Asset Multiple Accounts

**Feature Branch**: `056-asset-multiple-accounts`

**Created**: 2026-12-06

**Status**: Draft

**Input**: User description: "on the assets screen there needs to be the ability to specify multiple accounts for both income and expenses.  for income there needs to be a different list for income descriptions so that each account maintains is own list of descriptions.  allow a max of 5 accounts for each.  allow a max of 5 income descriptions per account."

## User Scenarios & Testing *(mandatory)*

### User Story 1 - Several Income Accounts, Each With Its Own Descriptions (Priority: P1)

On Edit Asset, the user links up to 5 income accounts to the asset and gives each one its own list of up to 5 income descriptions, then saves.

**Why this priority**: Income descriptions per account is the core change; it replaces the single income account and the asset-wide description list.

**Independent Test**: Link two income accounts with different descriptions, save, reopen the asset and see each account with its own descriptions.

**Acceptance Scenarios**:

1. **Given** an asset with one income account, **When** the user adds another income account, **Then** a new income account entry appears with its own empty description list.
2. **Given** two income accounts, **When** the user adds a description to the first, **Then** it appears only under the first account.
3. **Given** two income accounts with descriptions, **When** the user saves and reopens the asset, **Then** each account shows with exactly its own descriptions, in the order they were added.
4. **Given** an income account entry, **When** the user removes it and saves, **Then** the account and its descriptions are gone when the asset is reopened.
5. **Given** 5 income accounts, **When** the user looks for a way to add another, **Then** it is unavailable and the section says 5 is the most.
6. **Given** an income account with 5 descriptions, **When** the user tries to add a sixth, **Then** it is not added and a message says 5 is the most per account.
7. **Given** changed income accounts or descriptions, **When** the user cancels, **Then** the stored rules are unchanged.

---

### User Story 2 - Several Expense Accounts (Priority: P2)

The user links up to 5 expense accounts to the asset, then saves.

**Why this priority**: Completes the change; it is independent of income.

**Independent Test**: Link three expense accounts, save, reopen the asset and see all three.

**Acceptance Scenarios**:

1. **Given** an asset with one expense account, **When** the user adds another expense account, **Then** a new expense account entry appears.
2. **Given** expense accounts, **When** the user removes one and saves, **Then** it is gone when the asset is reopened.
3. **Given** 5 expense accounts, **When** the user looks for a way to add another, **Then** it is unavailable and the section says 5 is the most.
4. **Given** expense accounts are linked, **When** the section shows, **Then** the note says repayments or transfers to any of these accounts are treated as expenses for this asset.

### Edge Cases

- An account already chosen in the income list → not offered again in another income entry; the same applies within the expense list.
- The same account in both the income and expense lists, or linked by several assets → allowed (as today).
- An income or expense entry left with no account selected → not saved; a message asks for an account or removal of the entry.
- The account on an income entry with descriptions is changed → the descriptions stay with the entry, now under the new account.
- The same description under two different income accounts → allowed; uniqueness (ignoring letter case) is within one account.
- An income account with no descriptions → saves.
- A linked account is deleted → that entry is removed from every asset; for an income account, its descriptions go with it; other entries are kept.
- More than 5 accounts in a list, more than 5 descriptions for an account, the same account twice in one list, or an account the user does not own → rejected by the server, naming the field.
- Existing assets → the income account becomes the first income account, carrying over its first 5 descriptions in stored order; further descriptions, and descriptions on an asset with no income account, are dropped. The expense account becomes the first expense account.
- No accounts exist, or accounts cannot be loaded → as today: no account can be added, or an error shows in the section.

## Requirements *(mandatory)*

### Functional Requirements

- **FR-001**: The Cash Flow Rules section on Edit Asset MUST let the user add, change and remove up to 5 income accounts and up to 5 expense accounts per asset; all are optional.
- **FR-002**: Each income account MUST have its own list of income descriptions, added and removed as tags under that account.
- **FR-003**: An income account MUST hold at most 5 descriptions; each MUST be trimmed, 1–100 characters, unique within that account ignoring letter case, and free of card and labelled account numbers.
- **FR-004**: An account MUST appear at most once in the income list and at most once in the expense list.
- **FR-005**: Each account choice MUST list the user's accounts as today: "Name (Currency Code)", alphabetical by name ignoring letter case, excluding accounts already chosen in the same list.
- **FR-006**: The control to add an account MUST be unavailable at 5 accounts in that list, and the UI MUST say why.
- **FR-007**: Saved rules MUST keep the order in which accounts and descriptions were added.
- **FR-008**: Rule changes MUST be stored only when the asset is saved, and discarded on Cancel.
- **FR-009**: The server MUST validate every rule in FR-003 and FR-004, the 5-account limits, and account ownership, naming each failing field; the UI MUST apply the same rules with the same messages.
- **FR-010**: Rule changes MUST be recorded in the asset's audit entry.
- **FR-011**: Deleting an account MUST remove it from every asset's income and expense lists, with that income account's descriptions.
- **FR-012**: The section MUST stay usable by keyboard and screen reader, in both themes and on narrow screens.
- **FR-013**: Existing rules MUST be carried over once: each asset's income account and its first 5 descriptions in stored order, and its expense account; other descriptions MUST be dropped.

## Clarifications

### Session 2026-12-06

- Q: How are existing rules carried over when an asset holds more than 5 income descriptions, or descriptions with no income account? → A: Keep the income account and its first 5 descriptions; drop the rest and any descriptions with no income account.
- Q: When the user changes the account on an income entry that already has descriptions, what happens to them? → A: They stay with the entry and belong to the newly chosen account.

### Key Entities

- **Asset Income Account**: An account linked to an asset as a source of income, in order, with its own ordered list of up to 5 income descriptions. Up to 5 per asset.
- **Asset Expense Account**: An account linked to an asset for expenses and loan repayments, in order. Up to 5 per asset.
- **Income Description**: Text identifying income transactions for one asset income account.

### Constitution Scope

Tick each that applies, so plan can pick requirement IDs without rereading the spec:

- [x] Stores, changes or deletes data (DOT-002, OPS-001 migrations)
- [x] Creates or reads audit records (AUD-001)
- [x] Adds or changes endpoints, auth or input handling (SEC-001, SEC-004)
- [x] Handles personal, payment or financial data (SEC-003)
- [x] Changes UI in clutch-web (WEB-001, style guide)

## Success Criteria *(mandatory)*

- **SC-001**: A user can link 3 income accounts with 2 descriptions each and 2 expense accounts, and save, in under 2 minutes.
- **SC-002**: 100% of saved rules show unchanged, with each description under its own account, when the asset is reopened.
- **SC-003**: No asset can be saved with more than 5 accounts in a list, more than 5 descriptions on an income account, or the same account twice in one list.
- **SC-004**: No asset ever refers to a deleted account or another user's account.

## Out Of Scope

- None

## Assumptions

- This builds on 055 Asset Account Links (`src/clutch-web/src/features/assets/CashFlowRules.tsx`, `src/Clutch.API/Domain/Assets/Asset.cs`): the single income account, single expense account and asset-wide list of up to 20 descriptions become the lists above. Layout, headings, icons, helper text and the information control keep their existing look, repeated per entry.
- "Assets screen" means Edit Asset, where the Cash Flow Rules section is today; Add Asset and the system Savings asset are unchanged.
- The description rules other than the limit and the per-account uniqueness are the existing ones (`src/clutch-web/src/features/assets/assetCashFlowRules.ts`, `AssetValidator`), including the financial identifier rule.
- Ownership, edit leases, error format, audit storage and metrics follow the existing asset behaviour (`src/Clutch.API/Application/Assets/`).
- The account delete behaviour extends the existing unlinking in `AccountService.DeleteAsync`.
- The feature stores the rules only; it does not list, total or tag matching transactions.

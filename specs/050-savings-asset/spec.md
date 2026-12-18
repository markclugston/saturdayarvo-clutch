# Feature Specification: Savings System Asset

**Feature Branch**: `050-savings-asset`

**Created**: 2026-12-05

**Status**: Draft

**Input**: User description: "create a system asset called \"Cash at Bank\" that is always visible on the Assets screen.  it sums all the account's positive cash balances including negative balance + positive available balance that takes it over zero. this line item can not be deleted. this can not be negative. 
make sure that this item does not get double counted anywhere.  complete a full review of the code, however one spot i am aware of will be the net position on the dashboard.  make sure this cash at bank is not double counted anywhere including there."

## Code Review: Where Savings Could Be Counted

The review covered every place that totals assets or account balances:

| Place | What it totals today | Risk once Savings is an asset |
|---|---|---|
| Assets screen list and "Total" rows (`src/Clutch.API/Application/Assets/AssetService.cs`, `src/clutch-web/src/features/assets/AssetsPage.tsx`) | Each asset's latest valuation, per currency | None today. Savings must be added once per currency. |
| Dashboard Net Position card, Total Assets (`src/Clutch.API/Domain/Dashboard/NetPosition.cs`; 049 FR-005) | Asset valuations at month end **plus** every account value above zero | **Double count**: 049 FR-005 adds account values above zero to the Assets screen total. Once that total includes Savings, the same money would be added twice. Fixed by FR-009. |
| Dashboard Net Position card, Total Liabilities (049 FR-006) | Account values below zero | None: Savings holds only values above zero, so no account counts on both sides. |
| Dashboard Cash at Bank (End of Month) card and charts (`src/Clutch.API/Domain/Dashboard/CashAtBankDelta.cs`) | Money available to spend, including mortgage redraw | None: it does not read assets and is not added to any asset total. It keeps its own meaning (FR-010). |
| Asset create, edit, delete and valuation history (`AssetService.cs`, `AssetPage.tsx`, `DeleteAssetDialog.tsx`) | Stored assets only | Must refuse Savings (FR-006) and its name (FR-007). |
| A user's own asset holding hand-entered bank balances | Its valuations | None: no other asset may be named Savings (FR-007), and no such asset exists (Q3). |
| Accounts, mortgages, imports, transactions | Do not read assets | None. |

## Clarifications

### Session 2026-12-05

- Q1: The Dashboard's "Cash at Bank" and this asset use different rules under the same name. Which changes? → A: Cash at Bank on Dashboard stays as it is: all cash available to spend, including mortgage redraw, which can be taken out. The asset shows only money clean and clear of any debt, and is named "Savings", not "Cash at Bank", to avoid confusion.
- Q2: What happens to a user's own asset with the system asset's name? → A: All asset names are unique. The system Savings asset is identified as a system asset, and no other asset may be called Savings.
- Q3: What happens to existing assets with duplicate names or named "Savings"? → A: There are none; all current data is test data. No existing data is renamed or migrated to meet the name rule.

## User Scenarios & Testing *(mandatory)*

### User Story 1 - See Savings On The Assets Screen (Priority: P1)

A user opens Assets and sees a "Savings" line, marked as a system asset, holding the money in their accounts that is clear of debt, included in the currency total, without having entered it.

**Why this priority**: It is the feature.

**Independent Test**: With AUD accounts valued $3,000, −$1,000 with $1,500 available, −$200, and −$500,000 with $40,000 available, Assets shows "Savings" at $3,500.00 and the AUD total includes it once.

**Acceptance Scenarios**:

1. **Given** any user, **When** Assets opens, **Then** a "Savings" line is shown, even with no accounts and no other assets.
2. **Given** accounts in one currency, **When** Assets opens, **Then** Savings equals the sum of each account's value (FR-002) above zero, and the currency's total includes it.
3. **Given** every account is overdrawn with nothing available to bring it above zero, **When** Assets opens, **Then** Savings shows $0.00, never a negative amount.
4. **Given** a balance or available amount changes (an import, a new available amount, an account deleted), **When** Assets is next opened, **Then** Savings reflects it with no user action.
5. **Given** the Savings line, **When** the user reads it, **Then** it is visibly and accessibly identified as a system asset calculated from their accounts.

---

### User Story 2 - Savings Cannot Be Removed Or Changed (Priority: P1)

The Savings line has no delete or edit control, and no route lets a user delete it or enter a valuation for it.

**Why this priority**: A deleted or hand-edited Savings would no longer match the accounts it sums.

**Independent Test**: The Savings row offers no Delete or Edit control, and a direct request to delete or change it is refused.

**Acceptance Scenarios**:

1. **Given** the Assets screen, **When** the user looks at the Savings row, **Then** it has no Delete control and no Edit control.
2. **Given** a request made outside the screen to delete, edit or add a valuation to Savings, **When** it reaches the server, **Then** it is refused with an error and nothing changes.

---

### User Story 3 - Asset Names Are Unique (Priority: P2)

A user cannot give an asset the name of another of their assets, or the name "Savings".

**Why this priority**: Unique names stop two lines being taken for the same thing and stop a second "Savings" being added.

**Independent Test**: With an asset named "House", creating or renaming another asset to "house" or "Savings" is refused, with the reason shown on the Name field.

**Acceptance Scenarios**:

1. **Given** an asset named "House", **When** the user saves another asset named "House" or "house", **Then** the save is refused and the Name field says the name is already used.
2. **Given** any user, **When** they save an asset named "Savings" in any letter case, **Then** the save is refused and the Name field says the name is reserved for the system Savings asset.
3. **Given** an asset being edited, **When** it is saved with its own unchanged name, **Then** the save is accepted.
4. **Given** a name refused in the browser, **When** the same name is sent straight to the server, **Then** the server refuses it with the same reason on the name field.

---

### User Story 4 - Net Position Counts Savings Once (Priority: P1)

A user's Dashboard Net Position Total Assets counts the money in their accounts exactly once, through Savings.

**Why this priority**: The user asked that this asset is never double counted, naming Net Position.

**Independent Test**: With $10,000 of other assets and accounts as in User Story 1 at the month end, Total Assets is $13,500.00, not $17,000.00, and Total Liabilities is $460,200.00.

**Acceptance Scenarios**:

1. **Given** month-end data, **When** Dashboard opens, **Then** Total Assets equals the other assets' month-end valuations plus Savings at that month end, and nothing else.
2. **Given** the same data before and after this feature, **When** Dashboard opens, **Then** Total Assets, Total Liabilities, Net Position and the Cash at Bank card are unchanged.

### Edge Cases

- No accounts → Savings shows $0.00 (see Assumptions for its currency); the empty-list message no longer appears, as the list always has this line.
- Account with no balance and no available amount yet → adds nothing.
- Account balance −$1,000 with $1,500 available → adds $500.
- Account balance −$500,000 with $40,000 available (mortgage redraw) → adds nothing to Savings; it still counts in the Dashboard Cash at Bank card as today.
- Account balance $3,000, with or without an available amount → adds $3,000.
- Account balance of zero → adds nothing.
- Accounts in several currencies → one Savings line per currency held, each in its own currency's total; currencies are never added together.
- An account is deleted → its value leaves Savings.
- Name differing only by letter case or surrounding spaces from an existing name → treated as the same name.
- A mortgage linked to an account → counted only through that account's value, as today.

## Requirements *(mandatory)*

### Functional Requirements

- **FR-001**: The Assets screen MUST always show a line named "Savings" for each currency in which the user holds an account, and one line when they hold none.
- **FR-002**: Each account's value MUST be its latest balance, except that a negative balance has the account's latest available amount added to it. This is the account value rule of 049 FR-004, taken at the latest data rather than a month end.
- **FR-003**: Savings MUST equal the sum of the account values (FR-002) above zero for its currency. It MUST NOT be negative.
- **FR-004**: Savings MUST be included once in its currency's total on the Assets screen.
- **FR-005**: The Savings line MUST be identified as a system asset calculated from the user's accounts, in text that screen readers also announce.
- **FR-006**: Savings MUST NOT be deletable, editable or given valuations by the user. The screen MUST show no Delete or Edit control on it, and the server MUST refuse any such request.
- **FR-007**: Each asset name MUST be unique among the user's assets, compared as names elsewhere in the app are (ignoring letter case and surrounding spaces). "Savings" is reserved for the system asset and MUST NOT be used by any other asset.
- **FR-008**: A refused name MUST be refused in the browser and on the server by the same rule, with an error on the name field saying why.
- **FR-009**: Dashboard Net Position Total Assets MUST be the month-end valuations of the user's other assets plus Savings at that month end (FR-002 and FR-003 at the month end). Account values MUST NOT also be added on their own. This replaces 049 FR-005; its totals stay the same.
- **FR-010**: The Dashboard Cash at Bank card and charts MUST stay as they are: all cash available to spend, including mortgage redraw. They are not an asset and MUST NOT be added to any asset total.
- **FR-011**: Savings MUST be worked out from account data each time it is shown, so it always agrees with the accounts.
- **FR-012**: No total, card or chart MUST include the money in the user's accounts more than once, and no account value MUST count as both an asset and a liability.
- **FR-013**: The Savings row MUST follow the list standard, differing only in having no Edit or Delete control and in its system-asset marker.

### Key Entities *(include if feature involves data)*

- **Savings**: A calculated system asset per currency: name, currency, amount (sum of account values above zero) and the date of the latest account data it uses. Never stored as an editable asset.
- **Asset name**: Now unique per user, ignoring letter case and surrounding spaces; "Savings" reserved.

### Constitution Scope

Tick each that applies, so plan can pick requirement IDs without rereading the spec:

- [x] Stores, changes or deletes data (DOT-002, OPS-001 migrations)
- [ ] Creates or reads audit records (AUD-001)
- [x] Adds or changes endpoints, auth or input handling (SEC-001, SEC-004)
- [x] Handles personal, payment or financial data (SEC-003)
- [x] Changes UI in clutch-web (WEB-001, style guide)

## Success Criteria *(mandatory)*

- **SC-001**: For every edge case above, Savings equals the value worked out by hand, to the cent.
- **SC-002**: For any set of accounts and assets, the Assets screen total and the Dashboard Total Assets for the same date each include every account value above zero exactly once.
- **SC-003**: 100% of attempts to delete, edit or add a valuation to Savings are refused and leave the data unchanged.
- **SC-004**: 100% of saves with a duplicate or reserved name are refused, in the browser and on the server, with the reason on the name field.
- **SC-005**: Dashboard Total Assets, Total Liabilities, Net Position and Cash at Bank are the same before and after this feature for the same data.

## Out Of Scope

- None

## Assumptions

- The account value rule is the one Net Position already uses (`src/Clutch.API/Domain/Dashboard/NetPosition.cs`, `AccountValue`): a balance of zero or above is used as it is; an available amount is added only to a negative balance.
- "Latest" means each account's most recent balance and most recent available amount on or before today; the date shown under the amount is the latest of those dates across the accounts counted.
- Names are compared with the app's existing name rule (`src/Clutch.API/Domain/Shared/NameKey.cs`; `src/clutch-web/src/lib/nameKey.ts`).
- The system Savings lines (one per currency) share the name "Savings"; they are told apart by currency, and uniqueness applies to user assets and the reserved name.
- Savings is shown first in the list, before the user's own assets, which keep their existing order.
- With no accounts, the single Savings line is in AUD, the first supported currency (`src/Clutch.API/Domain/Shared/Currency.cs`); it adds $0.00 to an AUD total.
- No Edit control follows from the amount being calculated: there is nothing for a user to enter.
- Existing assets already have unique names and none is named "Savings" (Q3), so no existing data needs changing to meet FR-007.
- Existing sign-in, ownership, error format and data fetching behaviour apply unchanged (`.specify/docs/code-index.md`).

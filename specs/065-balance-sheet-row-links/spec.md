# Feature Specification: Balance Sheet Row Links

**Feature Branch**: `065-balance-sheet-row-links`

**Created**: 2026-12-10

**Status**: Draft

**Input**: User description: "on the balance sheet page make the assets in the assets list and the liabilities in the liabilities list clickable.  when you click them they take you to the asset or the account respectively.  that is open the edit asset screen from the assets tab or the edit account screen from the accounts tab.  if the screen is a popup then show it on the assets/accounts screen as it would if you opened it there."

<!--
  Clutch override. Be concise: one line per requirement or scenario, no repetition across
  sections. Behaviour already implemented in the code is settled (see .specify/docs/code-index.md):
  record it as an assumption, never as NEEDS CLARIFICATION.
-->

## Clarifications

### Session 2026-12-10

- Q: What should happen when the user clicks the "Savings" line in the Balance Sheet's Assets list? → A: Not clickable and no clickable styling, like "Other".

## User Scenarios & Testing *(mandatory)*

### User Story 1 - Open An Asset From The Assets List (Priority: P1)

On the Balance Sheet, the user clicks an asset line in the Assets list and the asset's edit screen opens in the Assets tab, exactly as if they had opened it from the Assets list there.

**Why this priority**: It is the main request: getting from a balance sheet figure to the thing behind it in one click.

**Independent Test**: With a "Property" asset on the Balance Sheet, clicking its line opens the Property asset's edit screen with Assets selected in the left navigation.

**Acceptance Scenarios**:

1. **Given** the Assets list shows an asset line, **When** the user clicks it, **Then** that asset's edit screen opens, Assets is selected in the left navigation, and the address is that asset's address, as when opened from the Assets tab.
2. **Given** the asset's edit screen opened from the Balance Sheet, **When** the user uses the browser's Back, **Then** they return to the Balance Sheet.

---

### User Story 2 - Open An Account From The Liabilities List (Priority: P1)

On the Balance Sheet, the user clicks a liability line and the account's edit screen opens in the Accounts tab, exactly as if they had selected the account there.

**Why this priority**: The other half of the request.

**Independent Test**: With a −$872,416.32 account listed as a liability, clicking its line opens that account's edit screen with Accounts selected in the left navigation.

**Acceptance Scenarios**:

1. **Given** the Liabilities list shows an account line, **When** the user clicks it, **Then** that account's edit screen opens and Accounts is selected in the left navigation, as when the account is selected in the Accounts tab.

---

### Edge Cases

- The "Other" line groups several assets or liabilities, so it is not clickable and does not look clickable.
- The "Savings" line in the Assets list totals the user's accounts and has no edit screen, so it is not clickable and does not look clickable.
- The asset or account was deleted after the Balance Sheet loaded: the edit screen shows what it already shows for a missing asset or account.
- With more than one currency, lines in every currency's lists behave the same.
- Keyboard users reach each clickable line with Tab and open it with Enter; screen readers announce it as a link or button naming the asset or account.

## Requirements *(mandatory)*

### Functional Requirements

- **FR-001**: Each asset line in the Assets list MUST open that asset's edit screen in the Assets tab, the same screen, address and navigation selection as opening it from the Assets list.
- **FR-002**: Each account line in the Liabilities list MUST open that account's edit screen in the Accounts tab, the same screen and navigation selection as selecting it in the Accounts list.
- **FR-003**: If the edit screen opened is shown as a popup in its own tab, the system MUST show it over that tab (Assets or Accounts), as when opened there.
- **FR-004**: The "Other" and "Savings" lines MUST NOT be clickable and MUST NOT show any clickable styling.
- **FR-005**: The whole of a clickable line MUST respond to the pointer, with a pointer cursor and a hover tint across the row (a list-standard difference the user approved on 2026-12-10), show the standard focus ring, and be usable by keyboard and screen reader.
- **FR-006**: Each Balance Sheet line MUST identify the specific asset or account it shows, so the click opens that one even when two have similar names.
- **FR-007**: The Balance Sheet's figures, order, grouping and layout MUST be unchanged.

### Key Entities *(include if feature involves data)*

- **Balance Sheet line**: an asset or account shown in the Assets or Liabilities list; now also carries which asset or account it is. The "Other" and "Savings" lines carry none.

### Constitution Scope

Tick each that applies, so plan can pick requirement IDs without rereading the spec:

- [ ] Stores, changes or deletes data (DOT-002, OPS-001 migrations)
- [ ] Creates or reads audit records (AUD-001)
- [x] Adds or changes endpoints, auth or input handling (SEC-001, SEC-004)
- [x] Handles personal, payment or financial data (SEC-003)
- [x] Changes UI in clutch-web (WEB-001, style guide)

## Success Criteria *(mandatory)*

- **SC-001**: Every asset and account line on the Balance Sheet (except "Other" and "Savings") opens its own edit screen in one click.
- **SC-002**: The edit screen reached from the Balance Sheet is the same as the one reached from the Assets or Accounts tab: same content, address and navigation selection.
- **SC-003**: Every clickable line can be opened by keyboard alone and passes the style guide's accessibility checks.

## Out Of Scope

- None

## Assumptions

- Today neither edit screen is a popup: the asset edit screen is the asset's page at its own address in the Assets tab, and the account edit screen is the account details page in the Accounts tab (`src/clutch-web/src/App.tsx`, `features/assets/assetRoute.ts`, `features/accounts/AccountDetails.tsx`). FR-003 therefore needs no popup handling unless that changes.
- Assets pages have their own addresses, but opening one today forgets the Balance Sheet, so Back lands on Accounts; this feature keeps the Balance Sheet underneath (plan research R1). Account pages have no address of their own, and this feature does not add one (settled in `App.tsx`).
- The Assets list holds stored assets plus one system "Savings" line per currency, which totals the accounts; it never lists individual accounts, so only Liabilities lines open an account (`src/Clutch.API/Domain/Dashboard/BalanceSheet.cs`). Savings has no edit screen in the Assets tab either (`features/assets/AssetsPage.tsx`).
- Ownership checks on opening an asset or account are settled and unchanged: a line can only name the user's own assets and accounts (`src/Clutch.API/Application/Dashboard/BalanceSheetService.cs`).
- Row style follows the list standard (`clutch-ui-style` §12), which has no clickable rows; the clickable-row difference is approved and recorded in the plan's Complexity Tracking.

## References

- None

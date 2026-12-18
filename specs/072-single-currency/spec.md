# Feature Specification: Single Currency

**Feature Branch**: `072-single-currency`

**Created**: 2026-12-12

**Status**: Draft

**Input**: User description: "Remove multi-currency from the application. Clutch becomes single-currency: users no longer choose a currency for accounts, assets or anything else, no currency code (for example AUD) is shown anywhere in the UI, and wherever a currency symbol is required, $ is used."

## Clarifications

### Session 2026-12-12

- Q: When an imported CSV amount contains a currency code (such as "123.45 USD"), should import strip it and accept the amount, or reject it? → A: Strip any one supported currency code and accept the amount; refuse an amount with two or more codes; currency symbols such as $ stay unaccepted, as today.
- Q: When an asset has linked income or expense accounts previously in a different currency from the asset, should the dashboard asset net position card include them? → A: Yes. Every linked income and expense account is included, so some cards may show new or larger figures.

### Session 2026-12-13

- Q: Should import still recognise and strip currency codes in amounts? → A: No. Import does no currency-code check; an amount field holds a number only. This replaces the 2026-12-12 answer on currency codes.

## User Scenarios & Testing *(mandatory)*

### User Story 1 - Create And Edit Without A Currency (Priority: P1)

The user adds or edits an account or asset and is never asked for a currency.

**Why this priority**: Choosing a currency is the user-facing part of multi-currency that this feature removes.

**Independent Test**: Add an account and an asset, then edit each; check no currency field appears and both save.

**Acceptance Scenarios**:

1. **Given** the add-account form, **When** it opens, **Then** it has no currency field and the account saves without one.
2. **Given** the add-asset form, **When** it opens, **Then** it has no currency field and the asset saves without one.
3. **Given** an existing account or asset, **When** the user edits it, **Then** no currency field or currency code is shown.

---

### User Story 2 - See Amounts In $ With No Currency Code (Priority: P1)

Everywhere the user sees an amount (accounts, transactions, available balances, assets, valuations, cash flow, mortgages, imports, dashboard, balance sheet, shared balance-sheet text), it shows $ and never a currency code.

**Why this priority**: Showing no currency code is the visible outcome the user asked for.

**Independent Test**: With accounts and assets that were previously in AUD and USD, visit each screen and check every amount shows $ and no screen shows a currency code or name.

**Acceptance Scenarios**:

1. **Given** an account previously in USD with a balance of 1234.5, **When** the user views it, **Then** the balance shows $1,234.50 and no "USD" or "US$" appears.
2. **Given** any screen that showed a currency code or currency name, **When** the user views it, **Then** no currency code or currency name appears.
3. **Given** a figure that needs a currency symbol (amounts, chart axes, tooltips, shared text), **When** it is shown, **Then** the symbol is $.

---

### User Story 3 - One Set Of Dashboard And Balance Sheet Totals (Priority: P2)

Dashboard and balance sheet figures that were split by currency are shown as one set of totals across all of the user's accounts and assets.

**Why this priority**: With one currency, per-currency splits are duplicates; the main screens already work for single-currency users.

**Independent Test**: With accounts previously in AUD and NZD, open the dashboard and balance sheet; check each chart, card and total appears once and includes both accounts.

**Acceptance Scenarios**:

1. **Given** accounts previously in two currencies, **When** the user opens the dashboard, **Then** each chart and card appears once and its figures include every account.
2. **Given** assets previously in two currencies, **When** the user opens the balance sheet, **Then** it shows one set of lines and totals including every asset.
3. **Given** an asset previously in AUD with a linked income account previously in USD, **When** the user opens the dashboard, **Then** the asset's net position card includes that account's income.

---

### Edge Cases

- An account or asset previously in a currency with no decimal places (JPY) → its stored amounts are kept unchanged and shown with two decimal places (for example 1500 shows $1,500.00).
- An amount entered with more than two decimal places → refused, naming the field and why, as today for two-decimal currencies.
- A CSV import amount containing anything other than a number, such as a currency code ("123.45 USD") or symbol ("$123.45") → refused as an invalid amount, naming the row and field.
- An asset with linked income or expense accounts previously in a different currency → the dashboard asset net position card includes them, so it may show new or larger figures, or appear for an asset that previously had no card.
- An existing audit record that names a currency → left unchanged; new audit records name no currency.

## Requirements *(mandatory)*

### Functional Requirements

- **FR-001**: Users MUST NOT be asked to choose a currency anywhere in the application, including when adding or editing accounts and assets.
- **FR-002**: No currency code (such as AUD) or currency name (such as Australian Dollar) MUST be shown anywhere in the UI, including shared text the user copies.
- **FR-003**: Wherever an amount needs a currency symbol, the symbol MUST be $.
- **FR-004**: All amounts MUST be entered, validated, stored and shown with at most two decimal places.
- **FR-005**: Existing accounts, assets, transactions, balances, valuations and mortgage figures MUST keep their stored amounts unchanged; no conversion between currencies is applied.
- **FR-006**: Figures previously grouped by currency (dashboard charts and cards, balance sheet lines and totals) MUST be shown as one set covering all of the user's accounts and assets. Each asset's net position MUST include every income and expense account linked to it, including accounts previously excluded because their currency differed from the asset's.
- **FR-007**: The application MUST no longer store a currency for accounts or assets.
- **FR-008**: CSV import MUST keep accepting the amount formats it accepts today, including the choice of decimal separator, without depending on an account currency. Amount fields hold a number only: import MUST NOT recognise or remove currency codes, and a value containing one MUST be refused as an invalid amount.
- **FR-009**: New audit records MUST NOT include a currency; existing audit records MUST NOT be altered.

### Key Entities *(include if feature involves data)*

- **Account**: loses its currency; all other attributes unchanged.
- **Asset**: loses its currency; all other attributes unchanged.
- **Currency**: no longer a user-facing or stored concept; amounts are dollars with two decimal places.

### Constitution Scope

Tick each that applies, so plan can pick requirement IDs without rereading the spec:

- [x] Stores, changes or deletes data (DOT-002, OPS-001 migrations)
- [x] Creates or reads audit records (AUD-001)
- [x] Adds or changes endpoints, auth or input handling (SEC-001, SEC-004)
- [x] Handles personal, payment or financial data (SEC-003)
- [x] Changes UI in clutch-web (WEB-001, style guide)

## Success Criteria *(mandatory)*

- **SC-001**: 0 screens, forms, charts or shared texts show a currency code or currency name.
- **SC-002**: 100% of amounts shown use $ as the currency symbol.
- **SC-003**: 100% of existing accounts, assets and their amounts remain present with unchanged values after the change.
- **SC-004**: A user with accounts previously in several currencies sees each dashboard and balance sheet figure once.

## Out Of Scope

None

## Assumptions

- Ownership, sign-in, error format (ProblemDetails), validation, audit storage and telemetry follow the settled implementations listed in `.specify/docs/code-index.md`.
- Amounts keep the existing grouping and decimal display (`src/clutch-web/src/lib/formatCurrencyAmount.ts`), with $ in place of the currency's symbol.
- Stored amounts are taken as dollars as they stand; users with data in other currencies accept that it is now shown in $.
- Budget Review (071) already assumes a single currency and does not depend on this feature.

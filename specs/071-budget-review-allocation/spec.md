# Feature Specification: Budget Review & Manual Transaction Allocation

**Feature Branch**: `071-budget-review-allocation`

**Created**: 2026-12-12

**Status**: Draft

**Input**: User description: "Product Specification: Budget Review & Manual Transaction Allocation — a single place to review a month's spending by category and subcategory, see the transactions behind each total, and reallocate them one at a time or in bulk, including processing Unallocated transactions, with totals updating immediately." (full description retained in the conversation that created this spec; mockups in [References](#references))

## Clarifications

### Session 2026-12-12

- Q: No budget amounts exist today; where does the summary's budget come from? → A: This feature lets users set one monthly budget per category, applying to every month (FR-008, FR-008a, FR-008b).
- Q: How do incoming transactions count toward totals? → A: Only outgoing transactions are tracked; incoming ones are excluded (FR-006).
- Q: How does the existing group/category tree map to category and subcategory? → A: Groups and categories are the same thing: the top-level node is the category, and review drills down the hierarchy until there are no more subcategories (FR-010, FR-012).
- Q: Should the outgoing side of a transfer between the user's own accounts count as spending? → A: Yes, it counts like any other outgoing transaction; users allocate it as they choose (FR-006). Transfer handling is out of scope.
- Q: Can the user set a monthly budget on Unallocated? → A: No; Unallocated's summary shows spend and count only, with no budget and no variance (FR-008, FR-008a, FR-020).
- Q: When a category has spending allocated to itself as well as to its subcategories, should the breakdown entry for its own spending be selectable? → A: No; the entry only shows the parent's own total, and those transactions are found in the parent's list (FR-009).
- Q: When a user has accounts in more than one currency, how should Budget Review total their spending and budgets? → A: Clutch becomes single-currency. Budget Review totals every account together, shows no currency code (such as AUD) anywhere, and uses $ wherever it needs a currency symbol (FR-024). Removing multi-currency from the rest of the application is a separate feature.

## User Scenarios & Testing *(mandatory)*

### User Story 1 - Review A Month's Category Totals (Priority: P1)

The user selects the Budget button in the left navigation to open Budget Review, sees the selected month and a total for every category (Unallocated included), and moves to earlier or later months to review historical spending.

**Why this priority**: Every other story starts from the month and its category totals.

**Independent Test**: With transactions in two months, open Budget Review, check each category total for one month, move to the other month and check the totals change to that month's.

**Acceptance Scenarios**:

1. **Given** the user is signed in, **When** they select Budget in the left navigation, **Then** Budget Review opens as its own page and Budget is marked as the current page.
2. **Given** transactions in November 2026, **When** the user opens Budget Review on November 2026, **Then** each category shows its name and its total for November 2026 only, and the month is visible.
3. **Given** Budget Review on November 2026, **When** the user moves to the previous month, **Then** the month shows October 2026 and every total, count, summary and transaction list shows October 2026 data.
4. **Given** a month with no transactions, **When** the user selects it, **Then** every category shows a total of $0.00 and the month remains selectable and visible.

---

### User Story 2 - Inspect A Category (Priority: P1)

The user selects a category and sees its detail view: category information, a summary (total spend, transaction count, budget and variance), a subcategory breakdown, then the transactions that make up the total. The user can set the category's monthly budget there. Selecting a subcategory makes it the reviewed category, down as many levels as the tree has, and the context reads "Category > Subcategory > …".

![Category detail mockup](references/category-detail-mockup.webp)

**Why this priority**: Users find allocation errors by asking which transactions form a total.

**Independent Test**: Select Food with transactions in Groceries and Dining Out; check the summary, that the breakdown lists each subcategory total and appears before the transactions, then select Groceries and check only its transactions show.

**Acceptance Scenarios**:

1. **Given** Food with subcategories Groceries $1,432.20, Dining Out $267.00 and Takeaway $150.00, **When** the user selects Food, **Then** the summary shows total spend $1,849.20 and the transaction count, and the breakdown lists each subcategory and its total before the transaction list.
2. **Given** the Food detail view, **When** the user selects Groceries, **Then** the context shows "Food > Groceries" with the month, and the list shows only Groceries transactions for the month.
3. **Given** any transaction in the list, **When** it is displayed, **Then** its date, description, amount and current allocation are visible.
4. **Given** a category with no subcategories, **When** the user selects it, **Then** no breakdown is shown and the transaction list follows the summary.
5. **Given** Food > Groceries has subcategory Supermarket, **When** the user selects Supermarket in the Groceries breakdown, **Then** the context shows "Food > Groceries > Supermarket" and the user can return to Groceries or Food from the path.
6. **Given** Groceries with no budget for November 2026, **When** the user sets its budget to $1,600.00, **Then** the summary shows budget $1,600.00, remaining $167.80 and variance -$167.80 (under budget) against spend of $1,432.20, without leaving the view; October 2026 still shows no budget.
7. **Given** an incoming transaction allocated to Groceries in the month, **When** the user reviews Groceries, **Then** it is not in the list, the count or the total.

---

### User Story 3 - Reallocate A Transaction (Priority: P1)

From the transaction list the user changes a transaction's allocation to another category, another subcategory, or Unallocated, without leaving the review context, and sees every affected total update.

![Category picker mockup](references/category-picker-mockup.png)

**Why this priority**: Correcting allocations is the purpose of the feature.

**Independent Test**: In Food > Groceries, move a $56.40 transaction to Household; check it leaves the list and Groceries, Food, Household and their counts change by $56.40 and one transaction, without navigating away.

**Acceptance Scenarios**:

1. **Given** a $56.40 transaction in Food > Groceries, **When** the user reallocates it to Household, **Then** it leaves the Groceries list, Groceries and Food totals fall by $56.40, Household rises by $56.40, transaction counts and summaries update, and the user stays on Food > Groceries.
2. **Given** a transaction in Food > Groceries, **When** the user reallocates it to Food > Dining Out, **Then** Groceries falls, Dining Out rises, and the Food total is unchanged.
3. **Given** a transaction in a category, **When** the user reallocates it to Unallocated, **Then** the category falls and Unallocated rises by its amount.
4. **Given** a reallocation the server rejects (for example a destination category that was deleted meanwhile), **When** it fails, **Then** the transaction keeps its previous allocation, the totals do not change, and the user sees an error naming the problem.

---

### User Story 4 - Process Unallocated Transactions (Priority: P2)

The user selects Unallocated, reviews transactions with no category, and allocates them to categories or subcategories, singly or in bulk.

**Why this priority**: Unallocated is the main queue of work, but it reuses the review and allocation of Stories 2 and 3.

**Independent Test**: With three unallocated transactions, select Unallocated, allocate one to Fuel; check Unallocated falls and Fuel rises.

**Acceptance Scenarios**:

1. **Given** unallocated transactions in the month, **When** the user selects Unallocated, **Then** its summary and its transactions for the month are shown like any other category's.
2. **Given** an unallocated transaction, **When** the user allocates it to Transport > Fuel, **Then** it leaves the Unallocated list and Unallocated, Transport and Fuel totals and counts update.

---

### User Story 5 - Bulk Allocation (Priority: P2)

The user selects several transactions in the list and applies one category or subcategory to all of them in a single action.

**Why this priority**: Saves effort when many transactions need the same correction; single reallocation already delivers the core value.

**Independent Test**: Select four Unallocated transactions, apply Groceries; check all four move and the totals change by their sum.

**Acceptance Scenarios**:

1. **Given** four selected transactions totalling $210.00 from Unallocated, **When** the user applies Food > Groceries, **Then** all four are allocated to Groceries, Unallocated falls by $210.00 and four transactions, and Groceries and Food rise by the same.
2. **Given** selected transactions from different current allocations (in a parent category's list), **When** the user applies one destination, **Then** each source total falls by its own transactions and the destination rises by the sum.
3. **Given** a bulk allocation where any transaction cannot be reallocated, **When** it is applied, **Then** none are changed, totals do not change, and the user sees which transactions failed and why.
4. **Given** transactions selected, **When** the user changes month or category, **Then** the selection is cleared.

---

### Edge Cases

- A category deleted while it holds allocated transactions → those transactions become Unallocated.
- A transaction allocated directly to a parent category that has subcategories → counted in the parent total and shown in the breakdown as an entry for the parent itself, so the breakdown still adds up to the parent total. That entry is not selectable.
- Reallocating to the transaction's current allocation → no change, no error.
- The same transaction reallocated in another browser tab meanwhile → the later change applies; the view shows the saved allocation after the change.
- A transaction list longer than one screen → follows the list standard.
- Selecting a destination with nothing selected for bulk allocation → the apply action is unavailable.
- A category deleted while it holds budgets → its budgets are removed with it.
- A budget entry that is not a valid currency amount, or is negative → refused in the UI and on the server, naming the field and why.
- A budget of $0.00 → a budget is set; remaining is minus the total spend and variance is the total spend (over budget).
- A transfer between the user's own accounts → its outgoing side is counted as spend wherever it is allocated (Unallocated until the user allocates it); its incoming side is excluded.
- A month whose category has spend but no budget → summary shows 0% of budget and no variance.

## Requirements *(mandatory)*

### Functional Requirements

- **FR-000**: Budget Review MUST be its own page, opened from a "Budget" button in the left navigation placed between the Dashboard and Accounts buttons; while it is open, Budget MUST show as the current page.
- **FR-001**: System MUST provide a Budget Review experience scoped to one selected month, with the selected month always visible.
- **FR-002**: Users MUST be able to move to the previous and next month; changing month MUST refresh every category total, subcategory total, transaction count, summary and transaction list to that month.
- **FR-003**: Budget Review MUST open on the last complete month by default, as the dashboards do, and MUST NOT show the current month, which has not ended (user feedback 2026-12-12).
- **FR-004**: The category overview MUST list every top-level category of the user, plus Unallocated, each with its name and its total for the selected month, including categories with a $0.00 total.
- **FR-005**: A subcategory's total MUST contribute to its parent's total at every level; a category's total MUST equal its own directly allocated transactions plus all of its subcategories' totals.
- **FR-006**: Budget Review MUST track outgoing transactions only. A category or subcategory total MUST be the sum of the outgoing transactions allocated to it or to any subcategory below it whose transaction date falls in the selected month. Incoming transactions MUST NOT appear in any total, count or transaction list in Budget Review. The outgoing side of a transfer between the user's own accounts (for example a credit-card repayment) counts like any other outgoing transaction.
- **FR-007**: Selecting a category MUST open its detail view headed by the category's name, with its path in the hierarchy beneath, then one group holding a summary, the subcategory breakdown when it has subcategories, and the transaction list, in that order.
- **FR-008**: The summary MUST follow the format of the category detail mockup: Total Spent (with the change from the month before), Budgeted, Remaining (budget minus total spend) and Variance (total spend minus budget, with the percentage under or over budget) over a bar showing the percentage of budget used. When no budget is set the summary MUST show 0% of budget, with no remaining or variance. Unallocated shows the same summary with no budget control. The number of transactions is shown under the Transactions heading.
- **FR-008a**: Users MUST be able to set, change and clear a budget amount for any of their own categories or subcategories (not Unallocated) from its detail view; the one amount applies to every month, past and future, without leaving the review. The amount MUST be a currency amount of zero or more, entered with the established currency entry control.
- **FR-008b**: Changing a budget MUST update the summary's budget and variance immediately; a refused change MUST leave the previous budget and show an error naming the field and why.
- **FR-009**: The subcategory breakdown MUST list each direct subcategory with its total for the month, and an entry for transactions allocated directly to the category itself when there are any. That entry MUST show only their total and MUST NOT be selectable; those transactions appear in the category's own transaction list.
- **FR-010**: Selecting a subcategory in the breakdown MUST make it the reviewed category: its detail view shows its own summary, its breakdown when it has subcategories, and its transactions, with the context showing the full path (for example "Food > Groceries > Supermarket"). Users MUST be able to return to any level of the path.
- **FR-011**: The review context MUST always show which category is being reviewed, its full path from the top-level category, and the selected month.
- **FR-012**: The hierarchy reviewed MUST be the user's existing category tree, with groups and categories treated alike: a top-level node is a category, and each node under it is a subcategory, to any depth, until a node has no subcategories.
- **FR-013**: The transaction list MUST show, for each outgoing transaction allocated to the current category itself in the month (a subcategory's are listed under the subcategory), its date, description, amount and current allocation (its category path).
- **FR-014**: Users MUST be able to change a transaction's allocation from the list to any category, any subcategory, or Unallocated, without leaving the current review context.
- **FR-015**: Users MUST be able to select several transactions in the list and apply one category, subcategory or Unallocated to all of them in a single action; a bulk allocation MUST apply to all of them or none.
- **FR-016**: After any allocation change, the source and destination category and subcategory totals, transaction counts, category summaries and the overview MUST show the new values without the user leaving or reloading the review.
- **FR-017**: A transaction removed from the current context by reallocation MUST leave the current transaction list.
- **FR-018**: The system MUST record each transaction's allocation persistently, so a reallocation is kept across sessions and seen wherever the transaction's allocation is read.
- **FR-019**: A transaction with no allocation, or whose category was deleted, MUST be treated as Unallocated.
- **FR-020**: Unallocated MUST behave in review like any other category (overview total, summary, transaction list, single and bulk allocation) but MUST NOT be renamed, deleted, given subcategories, or given a budget; a budget request for Unallocated MUST be refused.
- **FR-021**: Users MUST only see and reallocate their own transactions and allocate only to their own categories; any other destination or transaction MUST be refused.
- **FR-022**: A refused reallocation MUST leave the allocation and totals unchanged and show an error naming each failing transaction or field and why.
- **FR-023**: Each allocation change made in Budget Review MUST be audited, as transaction changes already are (`src/Clutch.API/Application/Transactions/TransactionService.cs`).
- **FR-024**: Budget Review MUST treat all amounts as one currency: totals, counts and lists MUST include every account's transactions together, Category Budget MUST have no currency, and no currency code (such as AUD) MUST be shown anywhere in Budget Review; amounts that need a currency symbol MUST use $.

### Key Entities *(include if feature involves data)*

- **Transaction Allocation**: the category (or none, meaning Unallocated) a transaction belongs to; one per transaction; changed by the user.
- **Category / Subcategory**: the user's existing category tree nodes (groups and categories alike); a top-level node is a category, every node below is a subcategory, and totals roll up through every level.
- **Unallocated**: a fixed, system-provided category meaning "no allocation"; not a node the user manages.
- **Monthly Category Total**: derived, not stored: the total and count of outgoing transactions in a category and its subcategories in one month.
- **Category Budget**: the amount the user plans to spend in one category each month; at most one per category; never for Unallocated; owned by the user; set, changed and cleared in Budget Review.

### Constitution Scope

Tick each that applies, so plan can pick requirement IDs without rereading the spec:

- [x] Stores, changes or deletes data (DOT-002, OPS-001 migrations)
- [x] Creates or reads audit records (AUD-001)
- [x] Adds or changes endpoints, auth or input handling (SEC-001, SEC-004)
- [x] Handles personal, payment or financial data (SEC-003)
- [x] Changes UI in clutch-web (WEB-001, style guide)

## Success Criteria *(mandatory)*

- **SC-001**: A user can go from opening Budget Review to seeing the transactions behind any subcategory total with one selection per level of its path (3 selections or fewer for a first-level subcategory such as Food > Groceries).
- **SC-002**: A user can reallocate a single transaction in 3 actions or fewer from the transaction list, without leaving the review.
- **SC-003**: A user can allocate 20 transactions to one destination in a single apply action.
- **SC-004**: After every allocation change, 100% of affected totals, counts and summaries show the new values, with visible feedback within 500ms of the action.
- **SC-005**: For every category in every month, the overview total equals the sum of its transaction list, and a parent total equals the sum of its breakdown entries.
- **SC-006**: Moving between months shows the newly selected month's figures with no figure from the previous month remaining.

## Out Of Scope

- Machine learning
- Categorisation suggestions (including the "Suggested by AI" section and percentages shown in the category picker mockup)
- Confidence scoring
- Automation
- Rules engines
- Forecasting
- Reporting enhancements
- Transaction import workflows
- Changes to account transaction screens
- Detecting, marking or excluding transfers between the user's own accounts
- Removing multi-currency from the rest of the application (a separate feature)

## Assumptions

- Transactions have no category today (`src/Clutch.API/Domain/Transactions/Transaction.cs`), despite the description's mention of categorising at import: every existing transaction starts Unallocated, and this feature introduces the allocation.
- Categories are the existing per-user category tree (`src/Clutch.API/Domain/Categories/CategoryNode.cs`); categories are created, renamed and deleted on the existing Categories page, not here.
- Ownership, sign-in, error format (ProblemDetails), validation, audit storage and telemetry follow the settled implementations listed in `.specify/docs/code-index.md`.
- Concurrent reallocation of the same transaction: last change wins; no edit leases (code-index default). The version check pattern applies if plan finds it needed.
- The transaction list follows the list standard (`clutch-ui-style` §12, reference `AssetsPage.tsx`) and cards follow the card standard; mockups illustrate content, not styling, which comes from the style guide.
- The mockup's Categories list with totals in the left navigation is illustrative only: the category overview sits inside the Budget Review page, and the left navigation gains only the Budget button (FR-000).
- Mockup elements the description does not ask for are not specified: merchant logos, the Edit Category and "…" buttons, search, filter and sort controls, Recent Categories in the picker, the category description text and icons. The picker must offer every category, subcategory and Unallocated; how is a plan decision.
- Months are calendar months by transaction date, across all of the user's accounts.
- A category has one budget, which applies to every month; changing it changes every month's figures (user decision 2026-12-12).
- A category's budget is its own amount: subcategory budgets do not add up into a parent's budget, and a parent's budget does not divide among its subcategories. Variance compares each category's own budget with its total spend, which includes its subcategories.
- Budget changes made in Budget Review are audited like allocation changes; allocations cleared and budgets removed by deleting a category on the Categories page are not audited by this feature.
- Amounts display in the existing currency format (`src/clutch-web/src/lib/formatCurrencyAmount.ts`), with $ and no currency code (FR-024).
- Clutch is single-currency. Removing the account and asset currency choice, and currency codes from other screens, is a separate feature; this feature does not depend on it.

## References

- [references/category-detail-mockup.webp](references/category-detail-mockup.webp) — mockup of the Groceries category detail for November 2026: month selector, summary boxes, category sidebar with totals, and a transaction list with a category control per row.
- [references/category-picker-mockup.png](references/category-picker-mockup.png) — mockup of the category picker opened from a transaction: search, AI suggestions (out of scope), recent categories and all categories with drill-in.

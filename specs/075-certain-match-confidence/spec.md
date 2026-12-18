# Feature Specification: Certain Matches And Allocation Confidence

**Feature Branch**: `075-certain-match-confidence`

**Created**: 2026-12-18

**Status**: Draft

**Input**: User description: "for the auto allocation of transactions to a category. the process needs to be 100% sure or it must then go to step 3 for the ml algorithm to make a decision. validate that both step 1 and 2 will only allocate a transaction if the transaction only has 1 option. if a merchant or the exact string has only been allocated to on category then it can be applied. if there are multiple matches, then it must go to step 3, ml. ml must look at patterns involving the date (time of the month, month of the year, etc.), the amount, and compare it to other allocations for this match if any exist. it must then make a decision if it meets its confidence level. the ui must always show a confidence level if it has been allocated. that is for step 1 and 2 it must be 100%, step 3 based on the ml confidence number. if it was manually allocated, show that it was manually allocated in place of the confidence level."

Further direction from the user while specifying: multiple matches are one example of step 3 being required, not the only one. The rule is inclusive: step 1 or step 2 must be 100% certain to allocate; if neither is, for any reason, step 3 must run. 100% certain means there is exactly one option; anything other than one option (none, or more than one) goes to step 3.

Update from the user: "add a button to the right of the month selector on the Budget screen that triggers a full relearning (retrain) for step 3, a rerun of the 13-month clash removal rule, then a full reallocation across the last 12 months of data. As this could take time, show a progress indicator with the ability to cancel the process. If cancelling would cause issues for the current step or leave the data in an inconsistent or corrupt state, then continue that step and show on screen as cancelling."

## Clarifications

### Session 2026-12-18

- Q: When a full relearn retrains the model, should step 3 allocations on transactions older than 12 months also be rescored by the new model? → A: The full relearn applies to all data, whatever its age: it retrains, reapplies the 13-month rule and reallocates every automatic allocation and Unallocated transaction, not only the last 12 months (this replaces the 12-month limit of the original request).
- Q: When a description or merchant has been allocated to several categories, may step 3 allocate it to a category outside that set? → A: Yes, but it must favour the user's: the categories of the match's manual allocations get extra weight, so step 3 keeps in line with them, and it allocates another eligible category (074 FR-030) only when that category still has the highest probability despite the extra weight.
- Q: How sure must step 3 be before it allocates a category the user has never used for that match? → A: The same rule as any step 3 allocation: the calibrated apply threshold (FR-012). No stricter threshold.

This feature changes the categorisation engine of feature 074 (`specs/074-categorisation-engine/spec.md`). Everything in 074 not changed here stays as it is. "Step 1", "step 2" and "step 3" are 074's Exact Description Matching, Normalised Merchant Matching and ML Classification.

## Validation Of The Current Engine

The user asked to validate that steps 1 and 2 only allocate when a transaction has one option. The current engine does not:

- Steps 1 and 2 use a consensus rule (`src/Clutch.API/Domain/Categorisation/Consensus.cs`, 074 Terms): they look at the 5 most recent learning signals only and apply a category when 4 of them agree. A key manually allocated to two categories can therefore still be allocated automatically, both when one of the latest 5 disagrees and when older signals disagree.
- A key with more than one category stops the pipeline and leaves the transaction Unallocated (074 FR-012), instead of passing it to step 3.

This feature replaces both behaviours (FR-001 to FR-005).

## Terms

- **Learning signal**, **description key**, **merchant key**, **manual categorisation**, **automatic categorisation**: as in 074.
- **Match**: the learning signals in the same direction as the transaction (incoming or outgoing) that share its description key or merchant key (including the merchant family of 074 FR-024).
- **Certain**: the key has exactly one option: its learning signals, all of them whatever their age, name exactly one category. One signal is enough. When they name more than one category, signals on transactions older than 13 months are set aside one at a time, oldest first, until the conflict ends or no such signal is left (FR-006). No signals (no option) or signals still naming more than one category (several options) is not certain.
- **Confidence**: how sure the engine was of an automatic categorisation: 100% for steps 1 and 2, the model's probability for step 3.
- **Full relearn**: a run the user starts from the Budget page that, in order, (1) retrains the step 3 model, (2) reapplies the 13-month rule (FR-006) to every key, then (3) reallocates every automatic allocation and Unallocated transaction, whatever its age, through the pipeline. Its three parts are its **phases**.
- **Safe point**: a moment in a full relearn where stopping leaves every allocation, the model and the learning signals consistent: between phases, or between batches (074 FR-062).

## User Scenarios & Testing *(mandatory)*

### User Story 1 - Steps 1 And 2 Allocate Only When There Is One Option (Priority: P1)

A description or merchant the user has always allocated to the same category is allocated automatically to that category. If the user has ever allocated it to more than one category, steps 1 and 2 do not decide; step 3 does.

**Why this priority**: Wrong automatic allocations undermine trust in every total on the Budget page; steps 1 and 2 must be certain.

**Independent Test**: Manually allocate "NETFLIX.COM" to Entertainment twice, then one older "NETFLIX.COM" to Subscriptions; check a new "NETFLIX.COM" is not allocated by step 1 or 2 and is handed to step 3.

**Acceptance Scenarios**:

1. **Given** every "SPOTIFY P1234" signal is Entertainment, **When** another "SPOTIFY P1234" is unallocated, **Then** step 1 allocates it to Entertainment (FR-001).
2. **Given** 5 "SPOTIFY P1234" signals of which 4, including the latest, are Entertainment and 1 is Subscriptions, **When** another "SPOTIFY P1234" is unallocated, **Then** step 1 does not allocate it and it goes to step 3 (FR-001, FR-003).
3. **Given** the 5 latest "SPOTIFY P1234" signals are Entertainment and an older one, on a transaction 6 months old, is Subscriptions, **When** another "SPOTIFY P1234" is unallocated, **Then** step 1 does not allocate it and it goes to step 3 (FR-001).
4. **Given** "WOOLWORTHS ALTONA" and "WOOLWORTHS NEWPORT" signals are all Groceries, **When** "WOOLWORTHS LAVERTON" is unallocated, **Then** step 2 allocates it to Groceries (FR-002).
5. **Given** "WOOLWORTHS ALTONA" is Groceries and "WOOLWORTHS NEWPORT" is Household, **When** "WOOLWORTHS LAVERTON" is unallocated, **Then** step 2 does not allocate it and it goes to step 3 (FR-002, FR-003).
6. **Given** step 1 is not certain for a transaction, **When** it is evaluated, **Then** step 2 is tried next, and step 3 runs only if step 2 is not certain either (FR-004).
7. **Given** a key that is not certain and ML is inactive or not confident, **When** step 3 runs, **Then** the transaction stays Unallocated (FR-003).
8. **Given** "EFTPOS PURCHASE 4471" (no merchant) has one signal, Groceries, **When** another "EFTPOS PURCHASE 4471" is unallocated, **Then** step 1 allocates it to Groceries (FR-005).
9. **Given** "SPOTIFY P1234" signals on transactions from the last 13 months are all Entertainment and signals on transactions 14 months old are Subscriptions, **When** another "SPOTIFY P1234" is unallocated, **Then** the old signals are set aside and step 1 allocates it to Entertainment (FR-006).
10. **Given** "SPOTIFY P1234" has a Subscriptions signal on a transaction 20 months old, a Music signal 15 months old and Entertainment signals from the last 13 months, **When** another "SPOTIFY P1234" is unallocated, **Then** the 20-month signal is set aside, the conflict remains, the 15-month signal is set aside, and step 1 allocates it to Entertainment (FR-006).
11. **Given** "SPOTIFY P1234" has a Subscriptions signal 20 months old and Entertainment signals 15 months and 2 months old, **When** another "SPOTIFY P1234" is unallocated, **Then** only the 20-month signal is set aside, the conflict ends, the 15-month Entertainment signal still counts, and step 1 allocates it to Entertainment (FR-006).
12. **Given** every "GYM DIRECT DEBIT" signal is Fitness and all are on transactions more than 13 months old, **When** another "GYM DIRECT DEBIT" is unallocated, **Then** step 1 allocates it to Fitness: with no conflict, old signals still count (FR-006).
13. **Given** the user reallocates the one Subscriptions "SPOTIFY P1234" to Entertainment, **When** the key is re-evaluated, **Then** the key is certain again and step 1 allocates the remaining "SPOTIFY P1234" transactions to Entertainment (FR-001, 074 FR-043).

---

### User Story 2 - ML Learns From Description, Date, Amount And The Match's History (Priority: P1)

When steps 1 and 2 are not certain, step 3 decides using the transaction's description, when in the month and year it happened, its amount, and how the match's earlier allocations relate to those, and allocates only when it reaches its confidence level.

**Why this priority**: Descriptions shared by several categories (a supermarket used for groceries and for gifts, a transfer to the same payee for rent and for bills) can only be separated by date and amount patterns.

**Independent Test**: Manually allocate "TRANSFER TO JOHN SMITH" of $2,000 on the 1st of each month to Rent and of about $80 mid-month to Bills; check a new $2,000 transfer on the 1st is allocated to Rent by step 3 with its confidence shown, and a $500 transfer on the 20th stays Unallocated if the model is not confident.

**Acceptance Scenarios**:

1. **Given** the match above and ML active, **When** a $2,000 "TRANSFER TO JOHN SMITH" on the 1st is scored at or above the apply threshold for Rent, **Then** it is allocated to Rent by step 3 (FR-010, FR-012).
2. **Given** a match whose Gifts allocations all fall in December and its Groceries allocations in other months, **When** a December transaction for that match is scored, **Then** month of the year contributes to the prediction (FR-010).
3. **Given** a transaction with no match at all, **When** step 3 scores it, **Then** it is scored on its own date, amount and the other 074 features, with no match history (FR-011).
4. **Given** a prediction below the apply threshold, **When** it is scored, **Then** the transaction stays Unallocated (FR-012).
5. **Given** a match the user allocated to Rent and Bills, **When** step 3 scores a new transaction for it, **Then** Rent and Bills are weighted up, and another category is allocated only if it still has the highest probability and reaches the apply threshold (FR-010).

---

### User Story 3 - See How Each Transaction Was Allocated (Priority: P1)

On the Budget page transactions list, every allocated transaction shows how sure the allocation is: 100% for steps 1 and 2, the model's confidence for step 3, or, in the same place, an icon showing the user allocated it themselves.

**Why this priority**: The user can only trust automatic allocations, and spot ones to check, when they can see how they were made.

**Independent Test**: With one transaction of each kind in a month, open the Budget page and check the list shows "100%", a percentage below 100%, the manual allocation icon with its explanation, and nothing for the Unallocated one.

**Acceptance Scenarios**:

1. **Given** a transaction allocated by step 1 or 2, **When** it is listed, **Then** its confidence shows as 100% (FR-020).
2. **Given** a transaction allocated by step 3 with a model probability of 0.934, **When** it is listed, **Then** its confidence shows as 93% (FR-020, FR-021).
3. **Given** a transaction the user allocated, **When** it is listed, **Then** the manual allocation icon shows in the confidence column in place of a confidence, the word "Manual" does not appear, and hovering over or focusing the icon explains it was allocated by the user (FR-020, FR-024).
4. **Given** an Unallocated transaction, **When** it is listed, **Then** no confidence shows (FR-020).
5. **Given** the Budget page is open, **When** the engine allocates, changes or unallocates a transaction, **Then** its confidence updates with its category (FR-022).
6. **Given** a step 3 allocation kept by a retrain at a new probability of 0.81, **When** it is listed, **Then** its confidence shows as 81% (FR-021).

---

### User Story 4 - Relearn And Reallocate On Demand (Priority: P2)

From the Budget page the user starts a full relearn: step 3 is retrained, the 13-month rule is reapplied and all their transactions, whatever their age, are reallocated. While it runs they see its progress and can cancel it; cancelling never leaves their data half-changed.

**Why this priority**: After many manual corrections, the user wants to see their effect across the year straight away instead of waiting for the engine's own schedule.

**Independent Test**: With ML active and a year of history, press the button, watch the indicator move through relearning, checking and reallocating, and check every automatic allocation, of any age, now reflects the new model and rule. Start it again, cancel during reallocation, and check it shows "Cancelling" until the current batch finishes, then stops with the batches already done kept and every other transaction unchanged.

**Acceptance Scenarios**:

1. **Given** the Budget page, **When** it shows, **Then** a "Relearn" button sits immediately to the right of the month selector (FR-040).
2. **Given** no full relearn in progress, **When** the user presses the button, **Then** a full relearn starts and the button is replaced by a progress indicator showing the current phase and how far it has got, with a Cancel control (FR-041, FR-043).
3. **Given** a full relearn in progress, **When** it moves from relearning to checking to reallocating, **Then** the indicator shows each phase, and during reallocation how many of the transactions to reallocate are done (FR-043).
4. **Given** a full relearn in progress, **When** the user cancels at a safe point, **Then** it stops there and the page shows it was cancelled (FR-045).
5. **Given** a full relearn part way through a batch of reallocation, **When** the user cancels, **Then** the indicator shows "Cancelling" until the batch completes, then the run stops; the batches already done stay applied and the remaining transactions keep their previous allocation (FR-045, FR-046).
6. **Given** a full relearn training the model, **When** the user cancels, **Then** the new model is discarded, the previous model and every allocation stay as they were, and the run stops (FR-046).
7. **Given** a full relearn in progress, **When** the user leaves the Budget page and returns, or opens it in another tab, **Then** the same progress shows and the run has carried on (FR-044).
8. **Given** a full relearn completes, **When** the indicator finishes, **Then** the page shows it completed, the button returns, and the transactions list and totals show the new allocations and confidences (FR-047).
9. **Given** ML is inactive (074 FR-030), **When** the user runs a full relearn, **Then** relearning is shown as skipped and the checking and reallocating phases still run, using steps 1 and 2 only (FR-042).
10. **Given** a full relearn in progress, **When** the user allocates a transaction manually, **Then** their allocation saves at once and is kept, and the full relearn carries on (FR-048).

---

### Edge Cases

- "TRANSFER TO JOHN SMITH" has outgoing signals all Rent and an incoming signal Income → the incoming signal is ignored for an outgoing transaction, so there is one option and step 1 allocates Rent (FR-008).
- A description with no merchant (074 FR-020) and a single signal → one option, so step 1 allocates it; 074 FR-013's minimum of 3 signals no longer applies (FR-005).
- The merchant family's nearest evidence set (074 FR-024) names more than one category → not certain, goes to step 3; a wider family set is not tried.
- The user changed their mind about a key, allocating its newer transactions to a new category while older ones keep the old one → the key is not certain, so step 3 decides until the old category's signals are all on transactions older than 13 months; then the key is certain for the newer category without the user doing anything (FR-006, FR-007). Reallocating the older ones makes it certain straight away.
- A key whose conflicting signals are all older than 13 months (Groceries 20 months old, Gifts 15 months old) → the oldest is set aside, leaving Gifts as the one option, so step 1 or 2 allocates to Gifts (FR-006).
- Two conflicting signals on transactions with the same date → the one the user allocated earlier is set aside first (FR-006).
- A key with a conflict within the last 13 months → setting aside every older signal still leaves more than one category, so it goes to step 3.
- A key goes from certain to not certain after a manual allocation → every automatic allocation sharing it is re-evaluated (074 FR-043); step 1 and 2 allocations on it go through step 3 and either get an ML allocation with its confidence or return to Unallocated.
- "PAYPAL *" has manual allocations to Entertainment and Gifts, and a new "PAYPAL *" transaction looks like the user's Clothing purchases → step 3 weights Entertainment and Gifts up; it allocates whichever category then has the highest probability, Clothing included, if that probability reaches the apply threshold; otherwise the transaction stays Unallocated (FR-010).
- An ML probability of 0.996 → shows as 99%, never 100%, so 100% always means steps 1 or 2 (FR-021).
- A transaction allocated automatically, then reallocated by the user to the same category → it is now manual and shows the manual allocation icon.
- Transactions allocated before feature 074 are manual categorisations (074 FR-065) and show the manual allocation icon.
- The user presses the button while the engine's own run is in progress → that run stops at its next safe point and the full relearn starts (074 FR-054); if it is an overdue ML run (074 FR-055), the indicator shows "Waiting to start" until it finishes.
- The engine's own work becomes due during a full relearn (an import, or a manual allocation's re-evaluation, 074 FR-043) → it waits and runs after the full relearn; the user's own allocation still saves at once and wins (074 FR-050).
- The user presses the button in two tabs, or from two devices → only one full relearn runs; both pages show its progress (FR-041, FR-044).
- A retrain during a full relearn fails calibration (074 FR-033) → handled as in 074: step 3 allocations are re-evaluated without ML; the run carries on with checking and reallocating.
- A batch fails during a full relearn → retried as 074 FR-064; if it is finally skipped, the run completes and the page says some transactions could not be reallocated.
- The application restarts during a full relearn → the run does not resume; batches already done stay applied, and the page no longer shows progress (FR-049).
- Transactions dated more than 12 months ago → reallocated by the full relearn like any other; their learning signals also train the model and count for the 13-month rule.
- Cancel pressed twice, or pressed when the run is about to finish → the run ends once, as cancelled or completed, whichever reaches a safe point first.

## Requirements *(mandatory)*

### Functional Requirements

**Steps 1 and 2: certain only**

- **FR-001**: Step 1 MUST allocate a transaction only when its description key is certain: every learning signal sharing it, whatever its age, names the same category. This replaces the consensus rule of 074 for step 1.
- **FR-002**: Step 2 MUST allocate a transaction only when the merchant evidence it uses (the transaction's merchant key, or the nearest family set of 074 FR-024) is certain. This replaces the consensus rule of 074 for step 2.
- **FR-003**: When neither step 1 nor step 2 allocates a transaction for any reason (no option because there is no evidence, or more than one option in a key or family set), the transaction MUST go to step 3. This replaces 074 FR-012, so step 3 can now allocate a key that has more than one category. If step 3 does not allocate it, it stays Unallocated.
- **FR-004**: When step 1 is not certain for any reason, step 2 MUST still be tried; only when neither step 1 nor step 2 is certain does the transaction go to step 3. Either step being certain is enough to allocate.
- **FR-005**: Whether a step allocates MUST depend only on the number of options: exactly one allocates, any other number goes on. One signal is enough for steps 1 and 2, including for a description with no merchant. This removes 074 FR-013's minimum of 3 signals.
- **FR-006**: When a key's or family set's learning signals name more than one category, steps 1 and 2 MUST set aside the single oldest signal whose transaction is dated more than 13 months before the evaluation date (by transaction date; on equal dates, the one allocated earliest), then check again. They MUST repeat this only while the remaining signals still name more than one category and a signal older than 13 months remains. Exactly one category remaining is certain; more than one is not. A signal MUST NOT be set aside once the conflict has ended, or when there is no conflict, so allocations never expire and the user never has to redo them.
- **FR-007**: When a set-aside signal would make a key certain (a conflicting signal's transaction passes 13 months old), the engine MUST re-evaluate the transactions sharing that key within one day, without any user action.
- **FR-008**: Every step MUST compare a transaction only with learning signals in the same direction (incoming or outgoing), as in 074 FR-006. This covers deciding whether a key is certain, the 13-month rule (FR-006), and step 3's training, scoring and comparison with the match's history (FR-010). A signal in the other direction never creates, resolves or counts towards a conflict.

**Step 3: patterns**

- **FR-010**: Step 3 MUST learn from the transaction's description: its words and word pairs, its character fragments and its merchant key, as in 074 FR-032, so similar but not identical descriptions inform each other. It MUST also use the other features of 074 FR-032 (direction, account, amount bands), and in addition the transaction's date as patterns (day of the month, part of the month (start, middle, end), day of the week, month of the year) and its amount compared with the match's allocations: which categories the match's learning signals went to, and how close their dates and amounts are to this transaction's. This replaces 074 FR-032's exclusion of the transaction date and of other transactions' allocations. The match's learning signals MUST carry extra weight, so step 3 favours the categories the user has already allocated the match to. Step 3 MAY allocate a category eligible under 074 FR-030 that the match's learning signals never name, but only when, despite that weight, it has the highest probability and reaches the apply threshold (FR-012); there is no stricter threshold for it. The confidence shown (FR-021) is the probability after the weighting.
- **FR-011**: When the transaction has no match, step 3 MUST still score it, using its own description, date patterns, amount and the other features.
- **FR-012**: Step 3 MUST allocate only when its probability reaches the model's calibrated apply threshold, as in 074 FR-033 to FR-036. Calibration MUST measure precision without a learning signal's own allocation informing its own prediction, so the match's history does not overstate the model's precision.

- **FR-013**: Step 3 MUST keep 074's machine learning practice for how much evidence it needs: ML is active only with at least 20 learning signals and 2 categories of at least 5 each, and predicts only categories with at least 5 signals in the transaction's direction (074 FR-030). The one-signal rule of FR-005 applies to steps 1 and 2 only.

**Showing confidence**

- **FR-020**: The Budget page transactions list MUST show, for every allocated transaction beside its category: "100%" for a step 1 or 2 allocation; the step 3 confidence as a percentage; the manual allocation icon (FR-024) for a manual categorisation. All three show in the same column, right aligned with its header. An Unallocated transaction shows nothing. This replaces 074 FR-070's rule that automatic allocations carry no marker.
- **FR-021**: The step 3 confidence MUST be the model's probability for the allocated category when it was last scored (applied or kept, 074 FR-036), shown as a whole percentage rounded down, so it never shows 100%.
- **FR-022**: The confidence MUST change whenever the allocation, its source or its step 3 probability changes, and an open Budget page MUST show it with the category, the same way and at the same moments as automatic allocations (074 FR-071).
- **FR-023**: Each automatic allocation MUST keep its confidence with its stage, so it shows without rescoring. The audit entry of every automatic allocation change MUST record the confidence (074 FR-081).
- **FR-024**: A manual categorisation MUST be shown by an icon, not the word "Manual", in the confidence column. Its meaning MUST be clear: hovering over or focusing it MUST show a short explanation that the user allocated this transaction themselves, and screen readers MUST announce the same. The icon MUST be distinct from any percentage and from the icons already used on the Budget page.

**Full relearn**

- **FR-040**: The Budget page MUST show a "Relearn" button immediately to the right of the month selector. Its tooltip and accessible name MUST explain that it retrains and reallocates all transactions.
- **FR-041**: Pressing the button MUST start a full relearn for the user: (1) retrain the step 3 model on every learning signal, whether or not signals changed since the last training (overriding 074 FR-035 and the 30-second wait of 074 FR-039); (2) reapply the 13-month rule (FR-006) to every description key, merchant key and family set; (3) re-evaluate through the pipeline every automatic allocation and Unallocated transaction, whatever its age. Manual categorisations are never changed (074 FR-002). At most one full relearn MUST run per user; while one runs, the button MUST NOT start another.
- **FR-042**: When ML is inactive (074 FR-030), the full relearn MUST skip phase 1, say so in the indicator, and run phases 2 and 3 with steps 1 and 2 only.
- **FR-043**: While a full relearn runs, the button's place MUST show a progress indicator naming the current phase (Relearning, Checking, Reallocating) and how far the run has got, with reallocation progress as transactions done out of the total. It MUST update at least every 5 seconds while the run progresses, without a reload.
- **FR-044**: A full relearn MUST carry on when the user leaves the Budget page or closes it. Every open Budget page of that user, in any tab or device, MUST show its current progress, and a page opened later MUST show it until the run ends.
- **FR-045**: The indicator MUST offer Cancel. Cancelling MUST stop the run at the next safe point. Until it stops, the indicator MUST show "Cancelling" and Cancel MUST NOT be available again.
- **FR-046**: Cancelling MUST NOT leave data inconsistent: a batch in progress MUST complete; a training run in progress MUST be discarded, leaving the previous model and its allocations in place (074 FR-064); a phase that cannot stop safely MUST finish first. Work already applied stays; transactions not yet reallocated keep their previous allocation and confidence.
- **FR-047**: When a full relearn ends, the page MUST show briefly whether it completed, was cancelled or did not complete because of an error, and how many transactions could not be reallocated, if any. The button MUST return. The transactions list and totals MUST show the new allocations and confidences (FR-022).
- **FR-048**: During a full relearn, the user's manual allocations MUST save and respond as usual and always win (074 FR-050). The full relearn MUST NOT be stopped by other engine runs; they wait and run after it, as for an overdue ML run (074 FR-055). When the user starts a full relearn while another run is in progress, 074 FR-054 applies: the full relearn waits, shown as "Waiting to start", for an overdue ML run. Only one full relearn MUST run at a time in an application instance, in one of its background slots (074 FR-060). While another user's relearn runs, or no background slot is free, a relearn stays "Waiting to start" and holds nothing up: the user's other engine work runs as usual. Waiting relearns MUST start oldest first.
- **FR-049**: A full relearn interrupted by an application restart MUST NOT resume; batches already done stay applied, and the engine's normal pending work (074 FR-063) carries on. The page MUST stop showing progress for it.
- **FR-050**: Every automatic allocation change made by a full relearn MUST be audited as any other (074 FR-081, FR-023), naming the full relearn as its trigger. Starting and cancelling MUST be available only to the signed-in user for their own data.

**Release**

- **FR-030**: When this feature is released, every automatic allocation MUST be re-evaluated through the changed pipeline in the background, so step 1 and 2 allocations that are not certain are decided again by step 3 and every step 3 allocation gets a confidence. Manual categorisations are never changed (074 FR-002).

### Key Entities *(include if feature involves data)*

- **Transaction Allocation** (extended from 074): adds the confidence of an automatic allocation (100% for steps 1 and 2, the step 3 probability).
- **Categorisation Model** (from 074): its features gain date patterns and the match's history.
- **Full Relearn Run**: one per user at a time: its state (waiting, running, cancelling, completed, cancelled, failed), current phase, progress (transactions done and total), and when it started and ended.

### Constitution Scope

Tick each that applies, so plan can pick requirement IDs without rereading the spec:

- [x] Stores, changes or deletes data (DOT-002, OPS-001 migrations)
- [x] Creates or reads audit records (AUD-001)
- [x] Adds or changes endpoints, auth or input handling (SEC-001, SEC-004)
- [x] Handles personal, payment or financial data (SEC-003)
- [x] Changes UI in clutch-web (WEB-001, style guide)

## Success Criteria *(mandatory)*

- **SC-001**: Across every acceptance scenario and the 074 reference history, steps 1 and 2 make zero allocations for a key whose learning signals name more than one category after setting aside conflicting signals older than 13 months.
- **SC-002**: On the 074 reference history, at least 99.5% of step 1 and 2 allocations match the user's label, and step 3 meets 074's 95% target including the transactions that steps 1 and 2 now pass to it.
- **SC-003**: On a reference history containing matches split by date or amount (such as a payee paid for rent at month start and for bills mid-month), step 3 allocates at least 80% of them to the labelled category, with at least 95% precision.
- **SC-004**: 100% of allocated transactions on the Budget page show a confidence or the manual allocation icon, and 0% of Unallocated transactions show one.
- **SC-005**: Within 2 minutes of release (074 SC-006 timing), no step 1 or 2 allocation remains on a key that is not certain.
- **SC-006**: After a completed full relearn, 100% of automatic allocations and Unallocated transactions, of any age, have been re-evaluated with the new model and rule, and 0 manual categorisations have changed.
- **SC-007**: In every cancellation test, at each phase and mid-batch, no batch is partly applied, the model is either the previous or the new one in full, and the run stops within one batch or training run of the cancel.
- **SC-008**: While a full relearn runs, its progress on the Budget page never goes more than 5 seconds without updating while work is being done.

## Out Of Scope

- None

## Assumptions

- An allocation's age (FR-006) is the age of its transaction, by transaction date, not when the user allocated it (user decision). 13 months is fixed by this specification, not a user setting.
- Re-evaluating within one day of a conflict resolving with age (FR-007) is a starting value: the user asked for conflicts to resolve over time, not at a set moment.

- The engine, its stages, thresholds, timing, telemetry and Budget page refresh are those of feature 074 as implemented (`src/Clutch.API/Domain/Categorisation/`, `src/Clutch.API/Application/Categorisation/CategorisationRunner.cs`, `src/clutch-web/src/features/budget/useCategorisationEvents.ts`). Only the rules named above change.
- The step 3 confidence level is 074's calibrated apply threshold (0.90 to 0.99 at 97% cross-checked precision); the user did not ask for a new one.
- The Budget page transactions list (`src/clutch-web/src/features/budget/BudgetTransactionsCard.tsx`) is the only place transactions are listed with their category, so it is where confidence shows. Its layout follows the list standard (`clutch-ui-style` §12).
- The manual allocation icon (FR-024) is chosen in the plan from the icon set the UI already uses (such as a person or hand icon), following the style guide's tooltip and accessibility rules.
- Steps 1 and 2 show 100% because they only allocate when certain; no probability is computed for them.
- The full relearn covers all of the user's transactions, whatever month the Budget page shows. 074 FR-070's rule that the engine shows no progress or job status is replaced for the full relearn only; the engine's own runs stay invisible.
- The full relearn is not resumed after a restart (FR-049) because it is a user action: the user can press the button again. Its progress reaches open pages the same way automatic allocations do (`useCategorisationEvents.ts`).
- The completion message follows the style guide's notification rules (`clutch-ui-style`).
- A retained step 3 allocation (074 FR-036, kept at 0.70 or more) shows its current probability, which may be below the apply threshold.
- Ownership, error format, validation, audit storage and telemetry follow the settled implementations in `.specify/docs/code-index.md`.

# Feature Specification: Intelligent Transaction Categorisation Engine

**Feature Branch**: `074-categorisation-engine`

**Created**: 2026-12-13

**Status**: Draft

**Input**: User description: "Design a complete product specification for an Intelligent Transaction Categorisation Engine for Clutch: a hybrid pipeline of Exact Description Matching, Normalised Merchant Matching, ML.NET Classification and an Unallocated fallback that learns from the user's manual allocations on the Budget page and categorises similar transactions automatically and invisibly in the background, favouring no categorisation over a wrong one. Strict priorities: data correctness, user trust and transparency, responsiveness, categorisation effectiveness, processing efficiency." (full description retained in the conversation that created this spec)

## Clarifications

### Session 2026-12-14

- Q: After the user sets a transaction to Unallocated, may the engine categorise that transaction automatically again? → A: Yes, freely, exactly as if it had never been categorised (User Story 3, FR-045).
- Q: How should automatic categorisations appear on the Budget page? → A: They are not distinguished at all. The allocation just happens: the transaction appears under its category on the Budget page like any other. There is no marker, explanation or review of any kind (FR-070).
- Q: How much evidence does merchant matching need? → A: One learning signal. A shorter merchant name that the user's transactions show by itself also covers the longer names starting with it (FR-022, FR-024).
- Q: When a manual categorisation changes the evidence for a description or merchant key, should automatic categorisations sharing that key that a later stage made (such as ML) go back through the whole pipeline? → A: Yes. Every automatic categorisation sharing an affected key is re-evaluated through the full pipeline straight away, whichever stage made it (FR-043).
- Q: When a description or merchant key has agreeing learning signals that are too few for its stage to apply, does the transaction pass on to later stages? → A: Yes. Too few agreeing signals count as no evidence, so the transaction passes on and ML may categorise it. Only an ambiguous key stops the pipeline (FR-012, FR-038).
- Q: Should the merchant key drop an Australian place name only when it comes after the first word, so a merchant whose name starts with a place keeps it? → A: Yes. Place names are removed only after the first word; the first word is never removed (FR-020).
- Q: May the engine run more than once at a time for a user? → A: No. At most one run per user at a time; a new run stops the one in progress and the new run goes on to complete (FR-054), except an overdue ML run, which is never stopped (FR-055).
- Q: When may stage 3 run? → A: Only once 30 seconds have passed since the user's last manual categorisation, to minimise ML training that gets cancelled. This replaces the 5-minute maximum wait (FR-034, FR-039).
- Q: What if the user keeps categorising and never pauses for 30 seconds? → A: After 4 manual categorisations (a bulk allocation counts as one) that stage 3 has not yet taken into account, an overdue ML run starts anyway. It takes priority: runs started by user actions wait for it instead of stopping it, and it completes. Afterwards the 30-second rule applies again, and if categorisations arrived that it did not take into account, stage 3 runs again under the normal rules (FR-055, FR-056).
- Q: What run telemetry should the engine emit? → A: Runs per hour, runs failed with an exception per hour, and each run's duration with the furthest stage it reached (1, 1–2 or 1–3) (FR-084 to FR-087, SC-012).
- Q: When ML is active and a retrain produces a model that cannot reach 97% precision at any threshold, what happens to existing ML categorisations? → A: Treat it like ML being inactive: every ML categorisation is re-evaluated through stages 1 and 2 without ML, and most return to Unallocated (FR-033, FR-036).
- Q: When a transfer is treated as a merchant, should each payee be its own merchant, or should all transfers share one merchant? → A: Each payee is its own merchant. "TRANSFER TO JOHN SMITH" has merchant key "TRANSFER JOHN SMITH", and the payee name is kept in full (FR-020).
- Q: When should an open Budget page show automatic categorisations? → A: Right after the run's stages 1 and 2 complete, and again after stage 3 completes; not on a fixed 30-second timer (FR-071).
- Q: Must the engine and Budget page refresh work with the API scaled out to several instances? → A: Yes, using only the existing database: no new infrastructure. Database polling is acceptable where needed, and the Budget page receives changes as server-sent events (FR-066).
- Q: For a description with no merchant, does exact matching need every learning signal ever made to agree, or only the recent ones? → A: At least 3 learning signals that agree under the normal consensus rule (4 of the 5 most recent, including the latest). Older disagreeing signals do not block it (FR-013).
- Q: Should ML categorise incoming transactions when the learning signals are all outgoing? → A: No. ML only predicts categories that have at least 5 learning signals in the transaction's own direction, so in practice incoming transactions stay Unallocated (FR-006, FR-030).

## Terms

- **Manual categorisation**: an allocation the user made on the Budget page, singly or in bulk (feature 071).
- **Automatic categorisation**: an allocation the engine made.
- **Learning signal**: a transaction whose current allocation is a manual categorisation to a category (not Unallocated). Only learning signals teach the engine.
- **Description key**: the transaction description with letter case and repeated spaces removed.
- **Merchant key**: the merchant identified from a description by the normalisation rules (FR-020).
- **Consensus rule**: for a key, look at its learning signals, latest decision first, at most the 5 most recent. The key agrees on category C when every signal names C (fewer than 5 signals), or when at least 4 of the 5 most recent name C and the most recent names C. Any other mix means the key is **ambiguous**.

## User Scenarios & Testing *(mandatory)*

### User Story 1 - Identical Transactions Follow A Manual Categorisation (Priority: P1)

The user allocates one transaction on the Budget page. Every other unallocated transaction with the same description becomes allocated to the same category straight away, with no action from the user.

**Why this priority**: Repeated identical descriptions (subscriptions, regular shops) make up most of the repetitive work, and exact matching is the most reliable method.

**Independent Test**: With three unallocated "SNAP FITNESS" transactions in three months, allocate one to Fitness > Gym; check the other two appear under Fitness > Gym and the Unallocated and Gym totals change in every affected month.

**Acceptance Scenarios**:

1. **Given** three unallocated "SNAP FITNESS" transactions, **When** the user allocates one to Fitness > Gym, **Then** the other two are allocated to Fitness > Gym and shown on the open Budget page within 2 seconds, and the user's own action gives feedback within 500ms as before.
2. **Given** "Woolworths  Altona" and "WOOLWORTHS ALTONA" (different case and spacing), **When** one is allocated manually to Groceries, **Then** the other is allocated to Groceries by exact matching.
3. **Given** "WOOLWORTHS ALTONA" has manual categorisations of Groceries, Household and Groceries (the latest), **When** another "WOOLWORTHS ALTONA" arrives, **Then** it stays Unallocated, because the description is ambiguous, and no later stage is tried.
4. **Given** a transaction the user allocated manually, **When** any learning changes afterwards, **Then** the engine never changes that transaction's allocation.

---

### User Story 2 - Merchant Variants Follow The Merchant's History (Priority: P1)

Descriptions that differ only by location, store number, reference or payment channel ("WOOLWORTHS ALTONA", "WOOLWORTHS NEWPORT", "WOOLWORTHS ONLINE") are recognised as one merchant and categorised from that merchant's manual history.

**Why this priority**: Merchant variants are the next largest group of repetitive work after identical descriptions.

**Independent Test**: Allocate "WOOLWORTHS ALTONA" to Groceries manually; check an unallocated "WOOLWORTHS ONLINE 1234" appears under Groceries.

**Acceptance Scenarios**:

1. **Given** manual categorisations of "WOOLWORTHS ALTONA" and "WOOLWORTHS NEWPORT", both Groceries, **When** "WOOLWORTHS ONLINE" is unallocated, **Then** it is allocated to Groceries by merchant matching.
2. **Given** only "WOOLWORTHS ALTONA" has a manual categorisation, as Groceries, **When** "WOOLWORTHS NEWPORT" is unallocated, **Then** it is allocated to Groceries by merchant matching (FR-022).
3. **Given** a description whose merchant key is generic ("TRANSFER", "DIRECT DEBIT", "PAYMENT"), **When** it is evaluated, **Then** merchant matching does not apply to it.
4. **Given** merchant BUNNINGS is ambiguous (signals split between Garden and Home), **When** an unallocated "BUNNINGS HOPPERS CROSSING" is evaluated, **Then** it stays Unallocated and the ML stage is not tried.
5. **Given** manual categorisations of "TRANSFER TO JOHN SMITH 0034821" and "TRANSFER TO JOHN SMITH 0041177", both Rent, **When** "TRANSFER TO JOHN SMITH 0051234" and "TRANSFER TO JOHN CITIZEN 0051235" are unallocated, **Then** the first is allocated to Rent by merchant matching, and the second is not, because its payee is a different merchant.
6. **Given** a manual categorisation of "MCDONALDS ALTONA ALTONA GATE AUS" (merchant "MCDONALDS GATE") as Dining, and a transaction "MCDONALDS LAVERTON LAVERTON AUS" (merchant "MCDONALDS"), **When** "MCDONALDS LAVERTON LAVERTON AUS" and "MCDONALDS KANGAROO F GAROO FLATV" are unallocated, **Then** both are allocated to Dining by merchant matching (FR-024).
7. **Given** "COLES" is manually categorised as Groceries and "COLES EXPRESS" as Fuel, **When** another "COLES EXPRESS" variant is unallocated, **Then** it is allocated to Fuel; a name with no decision of its own, such as "COLES ONLINE", stays Unallocated because the COLES family disagrees (FR-024).

---

### User Story 3 - Correct An Automatic Categorisation (Priority: P1)

The user changes an automatically categorised transaction to another category or to Unallocated on the Budget page. The engine learns from the change, and other automatic categorisations that relied on the old evidence are revised.

**Why this priority**: Users trust automation only if mistakes are easy to undo and are not repeated.

**Independent Test**: With five "SHELL COLES EXPRESS" transactions automatically categorised as Fuel from one manual decision, change one to Vehicle Maintenance; check the other four return to Unallocated (the description is now ambiguous) and the changed one stays Vehicle Maintenance.

**Acceptance Scenarios**:

1. **Given** a transaction automatically categorised as Fuel, **When** the user changes it to Vehicle Maintenance, **Then** it becomes a manual categorisation, the change is recorded as a correction of the stage that made it, and the engine never changes it while it stays manual.
2. **Given** automatic categorisations that relied on evidence the correction changed, **When** the correction is saved, **Then** each is re-evaluated against the current evidence and moved to the new result, which may be another category or Unallocated, within 2 seconds for exact and merchant matching or at the next ML run.
3. **Given** a transaction allocated manually to Vehicle Maintenance, **When** the user changes it to Unallocated, **Then** it stops being a learning signal at once, and every automatic categorisation is re-evaluated as though that allocation had never been made.
4. **Given** a transaction the user changed to Unallocated, **When** the engine evaluates unallocated transactions, **Then** it is evaluated exactly like a transaction that was never categorised, and may be categorised automatically by any stage whose evidence supports it.
5. **Given** an automatically categorised transaction, **When** the user applies the same category to it (singly or in bulk), **Then** its total is unchanged and it becomes a manual categorisation and a learning signal.

---

### User Story 4 - Machine Learning Categorises The Rest (Priority: P2)

Once the user has made at least 20 manual categorisations, the engine trains a personal model on them and categorises remaining unallocated transactions that exact and merchant matching could not, but only when the model is very confident and has proven itself on the user's own history.

**Why this priority**: It extends automation to new merchants and irregular descriptions, but carries more risk than the deterministic stages, so it comes after them.

**Independent Test**: With 40 manual categorisations across 3 categories (at least 5 each), wait 30 seconds after the last one; check a new "ANYTIME FITNESS NEWPORT" (no exact or merchant evidence) appears under Fitness > Gym, and a transaction scored below the apply threshold stays Unallocated.

**Acceptance Scenarios**:

1. **Given** 19 manual categorisations, **When** any engine run happens, **Then** ML does not train or categorise anything.
2. **Given** 20 or more learning signals and at least 2 categories with 5 or more signals each, **When** 30 seconds pass without another manual change, **Then** a model is trained and unallocated transactions without exact or merchant evidence are scored.
3. **Given** the user allocates transactions at 00:00, 00:10 and 00:25, **When** no further change follows, **Then** exactly one ML run starts, at 00:55, using the state as of 00:25.
4. **Given** a prediction at or above the model's apply threshold for a category with at least 5 signals, **When** it is scored, **Then** the transaction is categorised automatically; otherwise it stays Unallocated.
5. **Given** a trained model whose cross-checked precision on the user's own history is below 97% at every threshold from 0.90 to 0.99, **When** the run completes, **Then** the model categorises nothing.
6. **Given** the user categorises transactions at 00:00, 00:05, 00:10 and 00:15, never pausing 30 seconds, **When** the fourth categorisation is saved, **Then** an overdue ML run starts at once using the state as of 00:15, and categorisations the user makes while it runs do not stop it.
7. **Given** an overdue ML run that started with the state as of 00:15 and finished at 00:50, and a further categorisation at 00:40, **When** no further change follows, **Then** another ML run starts at 01:20, 30 seconds after the overdue run finished, and takes the 00:40 categorisation into account.

---

### User Story 5 - Large Histories And Imports Categorise In The Background (Priority: P2)

When the user imports a large file, or when the engine first starts with years of history, every unallocated transaction is evaluated in the background while the user carries on working normally.

**Why this priority**: Onboarding and backfills are where automation saves the most work, but they must never make the application slower or less reliable.

**Independent Test**: Import a file of transactions with existing learning signals; while the engine works, change months and allocate transactions on the Budget page; check each action gives feedback within 500ms (FR-061) and every eligible transaction is evaluated.

**Acceptance Scenarios**:

1. **Given** a confirmed import, **When** its transactions are saved, **Then** they are evaluated by exact and merchant matching in the background, and by the current model when ML is active, without retraining.
2. **Given** a background run of any size, **When** the user navigates, changes month or allocates, **Then** each action gives feedback within 500ms and nothing is locked or blocked.
3. **Given** a run interrupted by a restart or failure, **When** the application starts again, **Then** the work resumes from the current state, no transaction is lost or evaluated against stale evidence, and no manual allocation is overwritten.
4. **Given** the user allocates a transaction manually while the engine is evaluating it, **When** the engine tries to apply its result, **Then** the manual allocation wins and the engine's result is discarded.

---

### Edge Cases

- A category is renamed → learning and automatic categorisations are unchanged.
- A category is deleted → its transactions become Unallocated (feature 071). Manual ones stop being learning signals, and automatic ones lose their categorisation. All of them are evaluated again like any unallocated transaction. The engine never predicts the deleted category again, including from a model trained before the deletion.
- A category moves to a different parent → learning follows the category itself, not its name or path. Categories cannot be moved today (`src/Clutch.API/Application/Categories/CategoryNodeService.cs`), so this applies only if moving is added later.
- A merchant moves categories over time (the user starts putting BUNNINGS in Home instead of Garden) → the consensus rule moves the merchant to Home once 4 of the 5 latest decisions say so; in between it is ambiguous and abstains. A bulk recategorisation by the user moves it at once.
- The user sets a wrongly categorised transaction to Unallocated, and the evidence that categorised it still stands → the engine may categorise it the same way again (user decision, FR-045). Allocating it manually to the right category is what stops this.
- A transaction is deleted → it stops being a learning signal; automatic categorisations that relied on it are re-evaluated.
- ML categorised "ANYTIME FITNESS NEWPORT" as Fitness > Gym, then the user allocates another "ANYTIME FITNESS NEWPORT" to Health manually → the ML categorisation moves to Health by exact matching straight away. If the new evidence makes the description or merchant ambiguous instead, it returns to Unallocated (FR-043).
- An incoming transaction → it is matched only against incoming learning signals, by every stage including ML (FR-006, FR-030). The Budget page allocates outgoing transactions only, so in practice incoming transactions stay Unallocated: a model trained on outgoing signals never places a refund or credit under an expense category.
- Transfers to two payees whose names start with the same words ("JOHN SMITH", "JOHN SMITHSON") → the full payee name is kept, so they are different merchants (FR-020).
- A description identical except for a changing reference or date ("NETFLIX.COM 12/11") → no exact match; merchant matching handles it.
- Learning signals fall below the ML activation threshold (the user unallocates some) → ML deactivates, and every ML categorisation is re-evaluated without ML (most return to Unallocated).
- A retrain produces a model that fails calibration (FR-033) → treated exactly like ML deactivating: every ML categorisation is re-evaluated without ML (most return to Unallocated) until a later retrain passes.
- The user edits continuously, never pausing 30 seconds → after 4 categorisations that stage 3 has not taken into account, an overdue ML run starts anyway and completes (FR-055); afterwards the 30-second rule applies again (FR-056).
- The user categorises during an overdue ML run → their allocation saves and responds as normal, but the immediate exact and merchant re-evaluation of other transactions (FR-043) waits until the overdue run completes (FR-055).
- A run is in progress when another run starts for the same user (a manual categorisation during ML training, say) → the first run stops, keeping only batches it already completed, and the new run completes (FR-054). If the first run is an overdue ML run, it is not stopped: the new run waits for it (FR-055).
- The user has a bulk selection open on the Budget page when background categorisation changes rows in that list → rows are not removed from under the selection; the list shows the change once the selection is cleared or the view is refreshed.
- A user with no learning signals → nothing is categorised and no work is done.
- Two users with identical descriptions → each user's learning stays separate; nothing one user teaches affects another.

## Requirements *(mandatory)*

### Categorisation Approach (evaluation and recommendation)

The proposed four-stage hybrid is endorsed: deterministic stages handle the bulk of repetitive work with near-perfect precision, and ML covers only what they cannot. The following improvements are part of this specification:

1. **An ambiguous stage stops the pipeline.** A stage that has evidence but no consensus abstains for the whole pipeline instead of passing on to a less precise stage (FR-012).
2. **Automatic categorisations never teach the engine.** This prevents self-reinforcing errors (FR-040).
3. **Learning is derived from current state.** There is no separate training store to keep in step, so reversal and correction follow automatically (FR-042).
4. **The ML threshold is calibrated per model.** It is set from cross-checked precision on the user's own history, and the model is not used if it cannot meet the precision target (FR-033).
5. **Retained ML categorisations use hysteresis.** A retrain does not churn categorisations that are still well supported (FR-036).
6. **ML waits for a quiet period.** Stage 3 runs only after 30 seconds without a manual categorisation, so training is not started only to be cancelled by the next change; after 4 categorisations without a pause, an overdue ML run that cannot be stopped makes sure learning still happens (FR-034, FR-039, FR-055).
7. **Imports are scored without retraining.** The model only changes when learning signals change (FR-035).

**ML algorithm: LbfgsMaximumEntropy** (multinomial logistic regression), chosen against the candidates as follows:

| Algorithm | Small data | Probability quality | Explainability | Training / prediction | Verdict |
|---|---|---|---|---|---|
| LbfgsMaximumEntropy | Strong with L1/L2 regularisation on sparse text features | Softmax probabilities, well suited to thresholds | Linear weights give each feature's contribution | Seconds for tens of thousands of examples; microseconds per prediction; deterministic | **Recommended** |
| SdcaMaximumEntropy | Good, but needs more data to converge stably | Softmax probabilities | Linear weights | Built for very large data; stochastic, so results vary between runs | Second choice; less stable on the small, changing data a single user has |
| LightGbm | Overfits small, sparse text data | Raw scores need calibration | Tree ensembles are hard to explain per prediction | Slower, with many hyperparameters to maintain | Rejected |
| FastTree (via OneVersusAll) | Same as LightGbm | One-versus-all scores are not calibrated across classes | Poor | Binary trees wrapped per class; maintenance heavy | Rejected |
| OneVersusAll (with linear binary learners) | Adequate | Per-class scores need normalising to compare | Linear weights | Trains one model per category | Rejected; no benefit over native multiclass |

A single user's training data is bounded by their manual decisions (typically hundreds to tens of thousands), not by their transaction count. Text-dominated, sparse features favour a regularised linear model, and deterministic training gives reproducible, auditable results.

### Functional Requirements

**Pipeline**

- **FR-001**: The engine MUST evaluate unallocated transactions only through the stages Exact Description Matching, Normalised Merchant Matching, ML Classification, then Unallocated, in that order. The first stage that produces a result decides.
- **FR-002**: The engine MUST NOT change a manual categorisation, under any circumstances.
- **FR-003**: The engine MUST run automatically. The only user action it depends on is manual categorisation on the Budget page.
- **FR-004**: The engine MUST evaluate every unallocated transaction of the user, whatever its date or account, and MUST re-evaluate automatic categorisations whenever the evidence they rely on changes.
- **FR-005**: Each user's learning MUST use only that user's own transactions and categories. Nothing learned from one user may influence another user's categorisation.
- **FR-006**: A transaction MUST only be matched against learning signals in the same direction (incoming or outgoing), in every stage, ML included (FR-030).

**Stage 1 – Exact Description Matching**

- **FR-010**: Two descriptions MUST match exactly when their description keys are equal (letter case ignored, leading, trailing and repeated spaces ignored; every other character significant).
- **FR-011**: When the description key's learning signals agree under the consensus rule, the engine MUST categorise the transaction to the agreed category. One learning signal is enough evidence.
- **FR-012**: When a description key (FR-011) or merchant key (FR-021) has learning signals but is ambiguous, the engine MUST leave the transaction Unallocated and MUST NOT try any later stage.
- **FR-013**: For a description with no merchant (its merchant key is empty or generic, FR-020), exact matching MUST require at least 3 learning signals that agree under the consensus rule. Older signals outside the consensus window do not block it, so the user can change their mind.

**Stage 2 – Normalised Merchant Matching**

- **FR-020**: The merchant key MUST be produced by these rules, in order:
  1. Upper case, collapse spaces.
  2. Remove payment-channel prefixes and markers (such as "EFTPOS", "VISA PURCHASE", "DEBIT CARD PURCHASE", "POS", "SQ *", "PAYPAL *").
  3. Remove dates, times, standalone numbers, masked card numbers, store numbers ("#123") and reference codes (tokens of 6 or more characters mixing letters and digits). Keep names that contain digits, such as "7-ELEVEN".
  4. Remove web suffixes (".COM", ".COM.AU", ".NET"), trailing state, territory and country codes ("VIC", "NSW", "AU", "AUS"), known Australian place names that come after the first word (the first word is never removed as a place name; a name of several words, such as "HOPPERS CROSSING", is removed only as a whole, longest name first), and channel words ("ONLINE", "APP", "MOBILE", "PTY LTD").
  5. Keep at most the first 3 remaining words.

  A transfer (a description whose first remaining word after rule 2 is "TRANSFER") is the exception. Its merchant key is "TRANSFER" followed by the payee, with "TO" and "FROM" dropped. The payee name is kept in full: rules 4 and 5 do not remove or cut any of its words. Each payee is therefore its own merchant, and transfers to different payees never share evidence. A transfer with no payee left after rule 3 is no merchant.

  A merchant key shorter than 3 characters, or made only of generic words ("TRANSFER", "PAYMENT", "DIRECT DEBIT", "BPAY", "ATM", "INTEREST", "FEE", "WITHDRAWAL", "DEPOSIT"), is no merchant. Expected results:

  | Description | Merchant key |
  |---|---|
  | WOOLWORTHS ALTONA | WOOLWORTHS |
  | WOOLWORTHS NEWPORT 1234 | WOOLWORTHS |
  | WOOLWORTHS ONLINE | WOOLWORTHS |
  | SNAP FITNESS ALTONA VIC | SNAP FITNESS |
  | SQ *DUKES COFFEE MELBOURNE | DUKES COFFEE |
  | NETFLIX.COM 12/11 | NETFLIX |
  | 7-ELEVEN 2045 WERRIBEE | 7-ELEVEN |
  | ALTONA BAKERY | ALTONA BAKERY |
  | BUNNINGS HOPPERS CROSSING | BUNNINGS |
  | TRANSFER TO JOHN SMITH 0034821 | TRANSFER JOHN SMITH |
  | TRANSFER TO JOHN CITIZEN | TRANSFER JOHN CITIZEN |
  | TRANSFER 0034821 | (no merchant) |

- **FR-021**: When no exact evidence exists and the merchant key's learning signals agree under the consensus rule and meet the minimum evidence (FR-022), the engine MUST categorise the transaction to the agreed category.
- **FR-022**: One learning signal is enough evidence for merchant matching.
- **FR-024**: A merchant name that is the whole merchant key of one of the user's transactions, in any state, joins that key with every longer key that starts with the same words ("MCDONALDS" with "MCDONALDS GATE"). Evidence is taken from the nearest names first: the transaction's own merchant key; then, from that key down to the shortest such name, the key or leading words together with every longer key that starts with them. The first of these with any learning signal decides, or stops the pipeline when ambiguous (FR-012). Transfer payees (FR-020) are never joined. A change to a signal MUST re-evaluate every transaction in the families of its merchant key.
- **FR-023**: The normalisation rules and generic word list MUST be maintained centrally and versioned. A change to them MUST cause every merchant-matched categorisation to be re-evaluated.

**Stage 3 – ML Classification**

- **FR-030**: ML MUST be active for a user only while they have at least 20 learning signals and at least 2 categories with at least 5 learning signals each. ML MUST only predict, for a transaction, categories that have at least 5 learning signals in that transaction's direction; when no category qualifies, the transaction stays Unallocated.
- **FR-031**: The model MUST be a per-user multiclass classifier using LbfgsMaximumEntropy. It predicts the exact category node, at any depth, directly. It MUST NOT fall back to a parent category when unsure between subcategories; the transaction stays Unallocated.
- **FR-032**: The model's features MUST be:
  - the description key as word unigrams and bigrams, and as character 3- to 5-grams;
  - the merchant key, as a category;
  - direction;
  - account;
  - amount, as logarithmic bands.

  Transaction date, balance and other transactions' allocations MUST NOT be features: they add noise, leak stage 1 and 2 evidence, or do not generalise.
- **FR-033**: Each training run MUST calibrate an apply threshold by 5-fold cross-checking on the user's learning signals: the lowest probability from 0.90 to 0.99 at which predictions reach at least 97% precision. If no such threshold exists, or fewer than 20 cross-checked predictions reach it, that model MUST categorise nothing, and ML MUST be treated as inactive: every existing ML categorisation is re-evaluated through stages 1 and 2 without ML, and the previous model is not kept.
- **FR-034**: A change to learning signals MUST schedule an ML run 30 seconds later; each further change within that time MUST cancel it and reschedule 30 seconds after the latest change. While changes continue, the ML run keeps being rescheduled (FR-039) until an overdue ML run is due (FR-055). A run uses the state at the moment it starts.
- **FR-035**: Newly imported or newly unallocated transactions MUST be scored with the current model without retraining. Retraining MUST happen only when learning signals have changed since the model was trained.
- **FR-036**: In every stage 3 run, with or without retraining, every existing ML categorisation MUST be re-evaluated:
  - kept while the new model gives its category at least 0.70 and the category stays eligible;
  - changed when the new model predicts another category at or above the apply threshold;
  - otherwise returned to Unallocated.
- **FR-037**: Each training example MUST be weighted by transaction age: weight halves for every 24 months of age, with a minimum of 0.25. No learning signal is discarded for age.
- **FR-038**: Exact and merchant matching MUST take effect without waiting for ML: the work a new decision or deletion records for its own keys runs before any training or scoring. When a run has stage 3 due, the rest of its work waits for the model: the user's Unallocated and `Ml` transactions go through stages 1-3 once it is ready, and `Account` and `All` items continue after them (research R4, Stage 3 scope), so a long training delays only those. ML MUST only evaluate transactions for which stages 1 and 2 produced no result and found no ambiguous key. A key whose learning signals agree but are too few for its stage (FR-013, FR-022) counts as no evidence: the transaction passes on to the next stage.
- **FR-039**: Stage 3 (training or scoring) MUST run only when at least 30 seconds have passed since the latest change to learning signals (FR-034), or since the last overdue ML run completed if that is later (FR-056), except in an overdue ML run (FR-055). A run that reaches stage 3 sooner MUST stop after stage 2, and stage 3 MUST be scheduled for 30 seconds after the latest change to learning signals (FR-034). This keeps ML training from starting only to be cancelled (FR-054) by the next change. When stage 3 is deferred, an Exact or Merchant categorisation with no stage 1 or 2 result MUST return to Unallocated at once; an ML categorisation with no stage 1 or 2 evidence and no ambiguous key MUST keep its category until the next stage 3 run.

**Learning**

- **FR-040**: Only learning signals MUST teach the engine. Automatic categorisations, Unallocated transactions and automatic categorisations the user left unchanged MUST NOT be used as learning.
- **FR-041**: Every manual categorisation MUST record that it is manual and when the user made it. The consensus rule orders by that time, latest first, and by transaction date when times are equal.
- **FR-042**: Exact and merchant evidence and ML training data MUST always reflect current transaction state. When a learning signal is added, changed or removed (set to Unallocated, category deleted, transaction deleted), the next evaluation MUST behave as if the old signal had never existed.
- **FR-043**: After a manual categorisation, a change to one, or its removal, the engine MUST re-evaluate the affected description key and merchant key immediately. Every automatic categorisation sharing either key, whichever stage made it, and every unallocated transaction sharing either key MUST then go through the full pipeline (FR-001). Stage 1 or 2 evidence, or an ambiguous key (FR-012), replaces an ML categorisation straight away rather than at the next ML run.
- **FR-044**: A user change to an automatic categorisation MUST be recorded as a correction, giving the stage, the automatic category and the user's category.
- **FR-045**: A transaction the user sets to Unallocated MUST be treated exactly as if it had never been categorised: it is eligible for automatic categorisation by any stage, including to the category the user removed.

**Consistency And Concurrency**

- **FR-050**: The engine MUST apply a result only if the transaction's allocation and source are unchanged since it was evaluated; otherwise the result MUST be discarded. A manual action always wins over a concurrent automatic one.
- **FR-051**: The engine MUST never categorise a transaction to a category that no longer exists or that belongs to another user.
- **FR-052**: Renaming a category MUST NOT change any learning or categorisation. Learning MUST be tied to the category itself, not its name or path.
- **FR-053**: Automatic changes MUST update every Budget page total, count and list the same way manual allocations do (feature 071, FR-005, FR-016). Totals MUST stay consistent at all times; partial results of a batch MUST never be visible.
- **FR-054**: At most one engine run (FR-084) MUST be in progress per user at any time, across every application instance. When a run starts for a user who already has one in progress, unless the run in progress is an overdue ML run (FR-055), the run in progress MUST stop at its next safe point, applying no further results, and the new run MUST proceed and complete. Batches the stopped run already completed stay applied (FR-062); its unfinished work is covered by the new run or recorded as pending (FR-063), so nothing is lost. Runs for different users MUST NOT wait on each other's lease. Background work (`Account`, `All`, stage 3) may wait for instance capacity (FR-060); immediate re-evaluation (FR-043) never does.
- **FR-055**: When stage 3 is needed (ML is active and learning signals have changed since the last training, FR-035) and 4 manual categorisations have been made that no stage 3 run has taken into account, without 30 seconds passing since the latest of them, the engine MUST start an overdue ML run straight away, without waiting the 30 seconds. Each allocation action by the user counts as one categorisation, however many transactions it covers: a bulk allocation counts once. An overdue ML run is not started by a user action, and it takes priority:
  - It goes through stages 1 to 3 using the state at the moment it starts, and it MUST complete; no newer run may stop it (FR-054).
  - A run that starts for the same user while it is in progress (including the immediate re-evaluation of FR-043 and imports) MUST wait, and start once the overdue run has finished. The user's own allocation is not engine work: it MUST still save and respond within the usual limits (FR-060, FR-061), and a manual change still wins over the overdue run's results (FR-050).
  - The 2-second targets for immediate re-evaluation (FR-043, SC-005, SC-009) are extended by however long the overdue run has left.
- **FR-056**: When an overdue ML run finishes, the 30-second rule applies again: stage 3 MUST NOT run again until 30 seconds have passed since the later of the overdue run finishing and the latest change to learning signals (FR-034), and the count of 4 (FR-055) starts again from the state the overdue run used. If manual categorisations were made after the overdue run took its state, stage 3 MUST run again so they are taken into account: 30 seconds after that later time, or as a new overdue ML run once 4 of them have built up, whichever comes first.

**Background Processing And Volume**

- **FR-060**: All engine work except the immediate re-evaluation in FR-043 MUST run in the background. No engine work may lock, freeze or delay navigation, month changes or allocation. Interactive requests MUST take priority over engine work.
- **FR-061**: Immediate exact and merchant re-evaluation (FR-043) MUST NOT delay the user's own allocation feedback beyond the 500ms constitution limit. Work beyond what fits MUST continue in the background.
- **FR-062**: Engine work MUST be divided into batches that each apply completely or not at all, newest transactions first. It MUST be safe to repeat, so redoing a batch never gives a different result for the same state.
- **FR-063**: Pending work MUST be worked out from stored state, not held only in memory. After a restart, every user whose learning signals, imports or rules changed since their last completed run MUST have that work resumed.
- **FR-064**: A failed batch MUST be retried at least 3 times with increasing delay, then skipped and logged; it MUST NOT stop other batches or other users' work. A failed training run MUST leave the previous model and its categorisations in place. A model that cannot be used (corrupt, or trained under an incompatible version) MUST be discarded and retrained.
- **FR-065**: When this feature is first released, every existing allocation MUST be treated as a manual categorisation, with the time of its latest allocation audit entry as its decision time (or the release time when it has none). Every user's unallocated transactions MUST then be evaluated in the background.
- **FR-066**: The engine (FR-054, FR-063) and the Budget page refresh (FR-071) MUST work with the API running as several instances, using only the existing database as the shared channel between them. A change made on one instance MUST reach the user's open Budget page on any instance.

**User Experience**

- **FR-070**: The engine MUST have no user interface of its own. Automatic categorisations MUST look exactly like manual ones on the Budget page: the transaction appears under its category and in that category's totals, with no marker or explanation. The engine MUST NOT show progress, job status, queues or completion messages.
- **FR-071**: An open Budget page MUST show automatic categorisations the next time it reads its data (navigation, month change, any allocation) and, while it stays open and without a reload, right after a run completes its immediate re-evaluation (FR-043), before any stage 3 or background work, right after it completes stages 1 and 2, and again right after it completes stage 3, whenever that stage applied a change. Rows MUST NOT be removed from under an active bulk selection; the page refreshes once the selection is cleared.

**Audit And Observability**

- **FR-080**: Each transaction MUST keep its current categorisation source (manual or automatic) and decision time, and for automatic ones the stage that made it, so that re-evaluation (FR-036, FR-043) and corrections (FR-044) know how it was made.
- **FR-081**: Every automatic categorisation change (applied, changed, returned to Unallocated) MUST write an append-only audit entry giving the transaction, the before and after allocation, the stage, the evidence (key and agreement count, or ML confidence) and the model version. Manual changes stay audited as today, with corrections identified (FR-044).
- **FR-082**: Engine metrics MUST record automatic categorisations, corrections and abstentions by stage, ML runs and their duration, pending work, and failures, each with a plain-English description.
- **FR-083**: Logs MUST NOT contain transaction descriptions, amounts or other financial details.
- **FR-084**: An engine run is one pass of the pipeline over a set of transactions for one user, whatever started it (a manual categorisation, an import, an ML run, an overdue ML run (FR-055), a retry or a resume after restart). Each retry attempt (FR-064) is a run of its own. Engine metrics MUST count every run as it starts, so that operators can see how many runs happen per hour.
- **FR-085**: Engine metrics MUST count every run that ends with an exception, once per run, so that operators can see how many runs fail per hour. A run that fails and is then retried counts once as failed, and its retry counts as a new run. A run stopped by a newer run (FR-054) is not a failure; it is counted separately as stopped.
- **FR-086**: Engine metrics MUST record how long each run takes, from start to finish, together with the furthest stage the run reached: stage 1 only, stages 1–2, or stages 1–3; and its outcome: succeeded, failed, or stopped by a newer run (FR-054). For example: a stage 1 run took 5 seconds, a stages 1–2 run took 15 seconds, a stages 1–3 run took 1 minute. The furthest stage is the last stage that evaluated at least one transaction in the run.
- **FR-087**: Engine metrics MUST NOT carry user identifiers, transaction details or any other value whose range grows with users or data; the only dimensions on run metrics are the furthest stage, the outcome and what started the run.

### Key Entities *(include if feature involves data)*

- **Transaction Allocation** (extended from 071): category or Unallocated, plus source (manual or automatic), decision time, and for automatic ones the stage that made it.
- **Learning Signal**: derived, not stored separately: a transaction whose current allocation is a manual categorisation to a category.
- **Description Key / Merchant Key**: derived from the description by FR-010 and FR-020; used to group learning signals.
- **Normalisation Rule Set**: versioned prefixes, noise patterns, place names, channel words and generic words used to derive merchant keys.
- **Categorisation Model**: one per user: trained model, training time, state of learning signals it was trained on, apply threshold, cross-checked precision, version.
- **Categorisation Work**: pending evaluation for a user: what changed (learning signals, import, rules, model) and the earliest time it may run (debounce).
- **Correction**: derived from audit: an automatic categorisation the user changed, with its stage, and the before and after categories.

### Constitution Scope

Tick each that applies, so plan can pick requirement IDs without rereading the spec:

- [x] Stores, changes or deletes data (DOT-002, OPS-001 migrations)
- [x] Creates or reads audit records (AUD-001)
- [x] Adds or changes endpoints, auth or input handling (SEC-001, SEC-004)
- [x] Handles personal, payment or financial data (SEC-003)
- [x] Changes UI in clutch-web (WEB-001, style guide)

## Success Criteria *(mandatory)*

Accuracy and learning are measured by replaying a labelled reference history in chronological order: the user's labels arrive as manual categorisations, and the engine's automatic categorisations are compared with the labels.

- **SC-001**: On the reference history, at least 98% of automatic categorisations match the user's label overall: at least 99.5% for exact matching, 98% for merchant matching and 95% for ML.
- **SC-002**: In use, no more than 2% of automatic categorisations are corrected by the user within 90 days of being made.
- **SC-003**: On the reference history, after the first 100 manual categorisations, at least 60% of later transactions are categorised automatically, and at least 85% of those whose description occurs 3 or more times.
- **SC-004**: When evidence is ambiguous, the engine makes zero automatic categorisations, across every ambiguity scenario in the acceptance tests.
- **SC-005**: Up to 1,000 transactions sharing a description or merchant with a new manual categorisation appear under the new category within 2 seconds.
- **SC-006**: Transactions that only ML can categorise are categorised within 2 minutes of the user's last change (30-second wait included).
- **SC-009**: After a correction, 100% of automatic categorisations relying on the corrected evidence are re-evaluated within 2 seconds (exact and merchant) or 2 minutes (ML), and the corrected category is not applied again to other transactions with the same description while the description is ambiguous.
- **SC-010**: Across fault tests that interrupt the engine at any point, 100% of runs resume with no manual allocation overwritten, no transaction skipped, and totals consistent.
- **SC-011**: 100% of automatic categorisation changes have an audit entry.
- **SC-012**: From the exported metrics alone, an operator can chart, per hour, the number of engine runs, the number that failed with an exception, and the run duration for each furthest stage reached (1, 1–2, 1–3); in fault tests, 100% of runs and 100% of failed runs are counted.

## Out Of Scope

- None

## Assumptions

- ML.NET is the selected machine learning platform (user decision); the algorithm and features above are named only because the description requires the recommendation to be justified.
- Allocation is one category node, or none, per transaction (`src/Clutch.API/Domain/Transactions/Transaction.cs`). Manual allocation, its audit (`TransactionAllocate`) and its UI are those of feature 071 (`src/Clutch.API/Application/Budget/AllocationService.cs`); this feature adds the source, decision time and stage.
- The Budget page (`src/clutch-web/src/features/budget/BudgetPage.tsx`) is unchanged except for picking up automatic categorisations while open (FR-071).
- Categories are created, renamed and deleted on the Categories page and cannot be moved (`src/Clutch.API/Application/Categories/CategoryNodeService.cs`). Deleting a category makes its transactions Unallocated (feature 071).
- Ownership, error format, validation, audit storage (the Audit table, append-only) and telemetry follow the settled implementations in `.specify/docs/code-index.md`.
- Transaction descriptions follow Australian bank formats; Clutch is single-currency (feature 072). The place-name list covers Australian suburbs, towns and cities.
- A labelled reference history, synthetic and modelled on Australian bank descriptions, is created for measuring SC-001, SC-003 and SC-004 in automated tests; no real user data is used.
- The consensus window (5 decisions, 4 agreeing), the ML thresholds (0.90 to 0.99 apply, 0.70 retain, 97% cross-checked precision), the 5-signal category minimum, the 24-month half-life, the 30-second quiet period and the overdue count of 4 are starting values chosen for precision. They are fixed by this specification, not user settings.
- There is no user setting to turn the engine off; the user stays in control through manual allocation, which always wins.
- Background work runs inside the existing API service. How it is scheduled and stored is a plan decision.
- The API may run as several instances behind a load balancer. No new infrastructure (message broker, cache or managed push service) is introduced by this feature (user decision).

# Feature Specification: Truncated Merchant Names

**Feature Branch**: `claude/allocation-merchant-matching-42069b`

**Created**: 2026-12-19

**Status**: Draft

**Input**: User description: "Automatic categorisation should treat merchant names that differ only because the bank cut a word short as the same merchant. Example: \"SHRI DURGA ENTERPRIS ONA NORTH VIC AU\" and \"SHRI DURGA ENTERPR ALTONA NORTH AUS\" (merchant keys \"SHRI DURGA ENTERPRIS\" and \"SHRI DURGA ENTERPR\") are one merchant, so a manual categorisation of one allocates the other through the merchant stage, without needing the model. Matching must be limited (same earlier words, the last word a shorter cut of the other, a minimum length) so unrelated merchants are not merged. Existing non-manual transactions should be re-evaluated; manual allocations are never changed."

Added by the user during planning: "stage 3 needs to be adjusted so that it takes in to account auto allocated values if they match on stage 1"; "stage 1 = 100%. stage 2 can be high but not 100% ... then stage 3 based on the model confidence"; "stage 3 confidence can drop to 90%"; "leave it up to the model. if its 100% sure, let it use that figure".

## User Scenarios & Testing *(mandatory)*

### User Story 1 - One decision covers a cut-off merchant name (Priority: P1)

The user categorises a merchant once, and transactions where the bank cut that merchant's name at a different point are allocated too.

**Why this priority**: It is the reported problem.

**Independent Test**: Categorise one spelling by hand and check the other spelling is allocated with no model present.

**Acceptance Scenarios**:

1. **Given** one manual categorisation of "SHRI DURGA ENTERPR ALTONA NORTH AUS" as Hair Cuts and no model, **When** "SHRI DURGA ENTERPRIS ONA NORTH VIC AU" is evaluated, **Then** it is allocated to Hair Cuts by the merchant stage at 90% (FR-001, FR-003, FR-012).
2. **Given** the manual categorisation is on the longer spelling instead, **When** the shorter one is evaluated, **Then** it is allocated the same way (FR-001).
3. **Given** the two spellings have manual categorisations in different categories, **When** a third transaction of this merchant with no exact match is evaluated, **Then** the merchant stage is not certain (FR-004).
4. **Given** "ACME CAFE NORTHERN" is manually categorised, **When** "ACME BAKERY NORTH" is evaluated, **Then** the names are not matched because an earlier word differs (FR-001).

![The user's unallocated rows 1 and 4 beside allocated rows of the same merchant](references/unallocated-cut-merchant-names.png)

---

### User Story 2 - Existing history is caught up (Priority: P2)

Transactions already imported are re-evaluated after release, so the user does not have to re-import or re-categorise.

**Why this priority**: The rows the user reported already exist.

**Independent Test**: With rows 1 and 4 unallocated before release, they are allocated after it with no user action.

**Acceptance Scenarios**:

1. **Given** existing unallocated transactions under a cut spelling, **When** the release is applied, **Then** they are allocated (FR-006).
2. **Given** a manual allocation under either spelling, **When** the release is applied, **Then** it is unchanged (FR-007).

---

### User Story 3 - The model learns from exact-match allocations (Priority: P2)

Transactions allocated by an exact description match also teach the model stage, and the model stage allocates from 90%.

**Why this priority**: A merchant categorised once by hand otherwise gives the model a single example, however often it repeats.

**Independent Test**: With fewer than 5 manual allocations in a category but 5 or more counting exact matches, the model stage can predict that category.

**Acceptance Scenarios**:

1. **Given** one manual allocation of "SHRI DURGA ENTERPR ALTONA NORTH AUS" as Hair Cuts and 4 exact-match allocations of it, **When** the model is next trained, **Then** Hair Cuts has 5 examples and is eligible (FR-008, FR-009).
2. **Given** allocations made by the merchant or model stage, **When** the model is trained, **Then** they are not used (FR-008).
3. **Given** the same history, **When** precision is measured, **Then** only manual allocations are scored, and never against a model trained on the same description's exact matches (FR-010).
4. **Given** an active model whose best eligible category has a probability of 0.91, **When** a transaction reaches the model stage, **Then** it is allocated and shows 91%, whatever the measured precision (FR-015).

### Edge Cases

- An exact-match allocation whose manual source changes category or is removed → it follows or stops counting before the next training (FR-008).
- A short name that is a cut of two longer names, neither a cut of the other ("ACME PRINT" with "ACME PRINTERS" and "ACME PRINTING") → it matches neither (FR-005).
- A last word shorter than the minimum ("ACME CAR", "ACME CARPETS") → not matched (FR-002).
- One-word merchant names → never matched this way, as there is no earlier word to agree (FR-002).
- Transfer payees ("TRANSFER JOHN SMITH", "TRANSFER JOHN SMITHSON") → never matched (FR-002).
- The two names keep different numbers of words ("ACME ENTERPR", "ACME ENTERPRIS ONA") → not matched (FR-001).

## Requirements *(mandatory)*

### Functional Requirements

- **FR-001**: System MUST treat two merchant keys as one merchant when they have the same number of words, every word but the last is identical, and one last word is the start of the other.
- **FR-002**: This MUST apply only to names of 2 or more words whose shorter last word has at least 5 characters, and never to transfer payees.
- **FR-003**: Manual categorisations under any spelling of one merchant MUST count as evidence for all of them, in the merchant stage, its merchant families (074 FR-024) and the model stage's history.
- **FR-004**: Existing certainty rules MUST apply to the combined evidence, in the same direction only; an exact description match still decides first.
- **FR-005**: A short name that matches two or more longer names which do not match each other MUST NOT be joined to any of them.
- **FR-006**: On release, every non-manual transaction MUST be re-evaluated; a later change to a signal MUST re-evaluate the transactions of every spelling.
- **FR-007**: Manual allocations MUST NOT be changed, and one user's decisions MUST NOT affect another user's transactions.
- **FR-008**: The model stage MUST train on manual allocations and on allocations made by the exact description match, and on no other automatic allocation. This replaces 074 FR-040 for the model stage only.
- **FR-009**: The same allocations MUST count towards the model stage's activation and category eligibility (074 FR-030).
- **FR-010**: Precision measurement MUST score manual allocations only, without training on exact-match allocations of a held-out description.
- **FR-011**: The exact and merchant stages MUST still take evidence from manual allocations only.
- **FR-012**: Confidence MUST be 100% for an exact-stage allocation; a merchant-stage allocation MUST show 95% when the evidence includes its own merchant name, and 90% when it rests only on a cut spelling of it or on a merchant family (074 FR-024). This replaces the merchant stage's 100% in 075 FR-020 and FR-021.
- **FR-013**: The model stage MUST show the model's probability as a whole percentage rounded down, with no ceiling, so it can show 100%. This replaces the 99% ceiling of 075 FR-021.
- **FR-014**: On release, existing merchant-stage allocations MUST receive the FR-012 confidence, even when their category does not change.
- **FR-015**: The model stage MUST apply a prediction of 90% or more. Measured precision is recorded but MUST NOT raise this threshold or stop the model being used. This replaces the calibrated threshold of 074 FR-033 and 075 FR-012.

### Constitution Scope

- [x] Stores, changes or deletes data (DOT-002, OPS-001 migrations)
- [x] Creates or reads audit records (AUD-001)
- [ ] Adds or changes endpoints, auth or input handling (SEC-001, SEC-004)
- [x] Handles personal, payment or financial data (SEC-003)
- [ ] Changes UI in clutch-web (WEB-001, style guide)

## Success Criteria *(mandatory)*

- **SC-001**: In the reported example, both unallocated rows are allocated to the user's category with no user action and no model.
- **SC-002**: No manual allocation changes as a result of the release.
- **SC-003**: None of the non-matching examples under Edge Cases is allocated from the other name.
- **SC-004**: A category with 1 manual allocation and 4 exact-match allocations is one the model stage can predict, once the model stage is active.
- **SC-005**: No merchant-stage allocation shows 100%, and a model-stage allocation shows the model's own figure.

## Out Of Scope

- None

## Assumptions

- The minimum of 5 characters and the 2-word minimum were chosen here; the description asked for a minimum without giving one.
- The 95% and 90% merchant figures are fixed values, not measured accuracy.
- "Confidence can drop to 90%" means the model stage always applies from 90%, accepting more wrong allocations.
- "Match on stage 1" means allocated by the exact description match; merchant-stage allocations do not teach the model.
- New exact matches alone do not start a retrain; they count at the next one (074 FR-035).
- No rule allocates by text closeness alone; the model's threshold still decides.
- The stored merchant name of a transaction is unchanged; only which names count as the same merchant changes.
- Cuts in an earlier word, misspellings and abbreviations are not truncation and are not matched.

## Affected Code

- `src/Clutch.API/Domain/Categorisation/`: merchant keys, families, confidence, model threshold and rule version.
- `src/Clutch.API/Application/Categorisation/`: evidence, training and re-evaluation.
- `src/Clutch.API/Application/Budget/BudgetReviewService.cs`: the confidence percentage the Budget page shows.
- `src/Clutch.API/Infrastructure/Categorisation/`: the release pass that re-evaluates existing transactions.
- `src/Clutch.API/Infrastructure/Persistence/`: the check on a model's recorded precision, and its migration.
- `tests/Clutch.API.Tests/Unit/Categorisation/`: matching, confidence and model rule tests.
- `tests/Clutch.API.Tests/Integration/Categorisation/`: allocation and re-evaluation tests.

## References

- [unallocated-cut-merchant-names.png](references/unallocated-cut-merchant-names.png): the reported transactions, with rows 1 and 4 unallocated.

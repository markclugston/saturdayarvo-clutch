# Implementation Plan: Truncated Merchant Names

**Branch**: `claude/allocation-merchant-matching-42069b` | **Date**: 2026-12-19 | **Spec**: [spec.md](spec.md)

## Summary

The model stage also trains on exact-match allocations (FR-008 to FR-010). Merchant evidence is gathered over every cut spelling of a name (FR-001 to FR-005), worked out from the user's own merchant keys when it is read. Stored keys do not change. Raising the merchant rule version makes the existing release pass re-evaluate every transaction (FR-006).

## Technical Context

**Baseline**: The existing stack and settled decisions in the code (see `.specify/docs/code-index.md`).

**Feature-specific changes**: No packages, endpoints or UI. One migration that changes a check constraint.

**Performance Goals**: Constitution defaults. The user's merchant keys are read once per run and grouped by leading words, so a spelling lookup does not scan them all.

**Constraints**: Only the user's own merchant keys and signals are read (FR-007).

**Scale/Scope**: One new domain type and changes to existing categorisation code.

## Design

- **Spellings** (new `MerchantSpellings`, built from a set of merchant keys): keys are grouped by all words but the last. `Of(name)` returns the name and the keys that are the same merchant (FR-001, FR-002, FR-005). `Related(name)` returns every key linked to it by any chain of cuts, ambiguous or not. The minimum cut length is a constant in `CategorisationSettings`.
- **Evidence** (`Evidence.Gather`): the own-key set is the signals under `Of(key)`. Family names are chosen as now (074 FR-024); each family's set takes the families of `Of(name)`. This keeps "ACME ENTERPR" and "ACME ENTERPRIS ONA" apart (spec Edge Cases). The model stage's history uses the same sets (FR-003).
- **Reading** (`EvidenceReader`, `CategorisationRunner`): all of the user's distinct merchant keys are read once per run and replace the per-batch prefix query. The signal query includes the spellings of each family name.
- **Training** (`TrainingDataAsync`): receives the same key set, so training history matches scoring history.
- **Re-evaluation** (`AffectedMerchantKeysAsync`): adds `Related` keys, so a signal change, or a new name that makes a cut ambiguous, reaches every transaction it can affect (FR-006).
- **New or removed names** (`CategorisationWork.AddNameChangesAsync`): also records work when the name has `Related` keys among those held.
- **Model examples** (FR-008, FR-009): `TrainingDataAsync` and `EligibilityAsync` also read rows that are `Automatic` at stage `Exact`. `TrainingExample` gains a flag marking them. The match history stays built from manual signals only.
- **Precision** (FR-010): `ModelTrainer` makes its folds from manual examples as now. Each fold also trains on the exact-match examples whose description and direction are not held out; the final model trains on all.
- **Threshold** (FR-015): `ThresholdCalibration` returns 0.90 with the precision measured at it, never null. The now unused target, prediction-count and highest-threshold constants are removed. Tests that expect a failed calibration are rewritten.
- **Confidence** (FR-012 to FR-014): `Evidence.Gather` gives each `MerchantEvidence` its confidence (constants in `CategorisationSettings`) and the decision carries it. `Confidence.Percent` returns 100 for `Exact` and rounds the stored value down for `Merchant` and `Ml`, with no cap. `Deterministic` also makes a change when only the confidence differs. `BudgetReviewService` shows the stored value for `Merchant` rows. No web change.
- **Schema** (FR-015; found during implementation): `CK_CategorisationModels_CrossCheckedPrecision` required 0.97 or more, so a measured precision below it could not be recorded. Migration `ModelPrecisionNoMinimum` relaxes it to 0 to 1. Its `Down` deletes the models the old check refuses (derived data, trained again from the decisions) before restoring it. A user with no stored model is now trained at the next scoring run.
- **Release**: `version` in `MerchantRules.json` goes from 2 to 3. `CategorisationBackfill` then re-keys, adds `All` work and requests scoring; the stored model is replaced.
- **Rollback**: reverting the code alone leaves rows at version 3 and the new allocations in place. To roll back, ship version 4 with the old matching, which re-evaluates everything.

## Constitution Check

*GATE: Must pass before Phase 0 research. Re-check after Phase 1 design.* Re-checked after design: no violations.

| ID | Applies | How the plan complies | Gate / evidence | Status |
|----|---------|-----------------------|-----------------|--------|
| ARC-001 | Yes | Matching rule is domain code with no persistence; nothing beyond the spec | Review | PASS |
| DOT-001 | Yes | Existing projects and target | Build, tests | PENDING |
| DOT-002 | Yes | Merchant key, training and eligibility queries change, through EF Core | Independent query review, SQL Server integration tests | PENDING |
| AUD-001 | Yes | Changes are audited by the existing writer; rows are only added | Integration test of the audit row, query review | PENDING |
| ENG-001 | Yes | Tests written and seen failing before each change | Test tasks, affected-tests selector | PENDING |
| OPS-001 | Yes | One constraint migration; release pass and rollback above | Release integration test | PENDING |
| SEC-001 | Marginal | No new endpoint; every read stays owner scoped | Ownership test, independent security review | PENDING |
| SEC-003 | Yes | No new logging of descriptions or names | Security review | PENDING |
| Perf & Observability | Yes | Existing run and change metrics cover it; one read per run | Query review | PENDING |

N/A: SEC-002 (no configuration or secrets), SEC-004 (no data entry), WEB-001 (no `clutch-web` change).

## Project Structure

### Documentation (this feature)

```text
specs/078-truncated-merchant-names/
├── plan.md
├── quickstart.md
└── tasks.md             # /speckit-tasks output
```

### Source Code (files this feature touches)

```text
src/Clutch.API/Domain/Categorisation/MerchantSpellings.cs            # new
src/Clutch.API/Domain/Categorisation/CategorisationSettings.cs
src/Clutch.API/Domain/Categorisation/MerchantRules.json
src/Clutch.API/Application/Categorisation/EvidenceReader.cs
src/Clutch.API/Application/Categorisation/CategorisationRunner.cs
src/Clutch.API/Application/Categorisation/CategorisationWork.cs
src/Clutch.API/Application/Categorisation/ModelTrainer.cs
src/Clutch.API/Application/Categorisation/ICategoryClassifier.cs
tests/Clutch.API.Tests/Unit/Categorisation/ModelTrainerTests.cs      # new
tests/Clutch.API.Tests/Integration/Categorisation/MlStageTests.cs
tests/Clutch.API.Tests/Unit/Categorisation/MerchantSpellingsTests.cs  # new
tests/Clutch.API.Tests/Integration/Categorisation/MatchingTests.cs
tests/Clutch.API.Tests/Integration/Categorisation/WorkRecordingTests.cs
tests/Clutch.API.Tests/Integration/Categorisation/ReleaseTests.cs
src/Clutch.API/Application/Budget/BudgetReviewService.cs
src/Clutch.API/Domain/Categorisation/CategorisationPipeline.cs
src/Clutch.API/Domain/Categorisation/Confidence.cs
src/Clutch.API/Domain/Categorisation/ThresholdCalibration.cs
tests/Clutch.API.Tests/Unit/Categorisation/ConfidenceTests.cs
tests/Clutch.API.Tests/Unit/Categorisation/MlRuleTests.cs
tests/Clutch.API.Tests/Integration/Categorisation/ConfidenceStorageTests.cs
```

**Structure Decision**: Existing layout, following sibling files.

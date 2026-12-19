# Validation: Truncated Merchant Names

## Query review (T024)

A separate pass by the implementing agent over the diff and the SQL logged by
`Exact_matches_train_the_model_and_no_other_automatic_allocation_does`.

| Query | Shape and SQL | Index and round-trips | Outcome |
|---|---|---|---|
| `EvidenceReader.MerchantKeysAsync` (new) | Owner-scoped `SELECT DISTINCT MerchantKey`, no tracking, one column | Served by `IX_Transactions_MerchantKey`. Once per evidence run (cached on the run), once per training and per affected-key lookup; it replaces the per-batch prefix query | Accepted |
| Evidence signals by merchant key | Unchanged filter; the key list now holds the spellings of each family name | Same index; the list grows only with the merchant's spellings | Accepted |
| Training rows (`TrainingDataAsync`) | Manual or `AutomaticStage = 'Exact'`, projected in SQL | Reads the owner's accounts; `AutomaticStage` is not in the allocation indexes, so automatic rows are looked up. Runs only when a model is trained or scored | Accepted |
| Eligibility rows (`EligibilityAsync`) | Same filter, two columns | Same as above | Accepted |

No query is made per row. No audit row is updated or deleted; a confidence change is audited by the
existing writer.

## Migration review (`ModelPrecisionNoMinimum`)

- Up: replaces one check constraint with a wider one. No data loss.
- Down: deletes the models with precision below 0.97 before restoring the constraint. A model is
  derived from the decisions and is trained again.
- The Audit table is not touched.
- `.specify/tools/test-seed-data.ps1`: PASS.

## Security review (T025)

A separate pass by the implementing agent over the diff.

- SEC-001: every new or changed read is filtered by the owner through `Accounts`; another user's
  decisions are covered by `A_different_earlier_word_or_another_users_decision_is_not_matched`.
- SEC-003: no logging added. The migration's SQL is a fixed statement with no input.
- No endpoint, authentication or input handling changed.

## Release and rollback (T026)

- Release: apply migration `ModelPrecisionNoMinimum`, then deploy. Merchant rules version 3 makes
  `CategorisationBackfill` re-key every transaction, queue a full re-evaluation and request
  scoring; the stored models are trained again.
- Rollback: reverting the code alone leaves rows at version 3 and the new allocations in place.
  Ship version 4 with the old matching, which re-evaluates everything. Roll the migration back only
  with that code, as above.

## Checks (T027)

`node scripts/affected-tests.mjs --run`: passed (.NET build, the affected .NET tests, the Budget browser
specs and style guide, and the script checks); entry in `specs/test-runs.json`.
`dotnet list package --vulnerable --include-transitive`: no vulnerable packages.
Converge: no remaining work. Seed data check: passed. Roadmap check: no items completed.

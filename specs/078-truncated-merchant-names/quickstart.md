# Quickstart: Truncated Merchant Names

Needs Docker running for the SQL Server integration tests. From the repository root:

```powershell
node scripts/affected-tests.mjs --run
```

It passes when the tests covering these scenarios pass:

| Scenario | Spec |
|---|---|
| One manual decision on either spelling allocates the other, with no model | US1 1-2 |
| Different categories across spellings are not certain | US1 3 |
| Each Edge Case pair is not matched | SC-003 |
| Existing rows are allocated after the rule version rises; manual ones are unchanged | US2, FR-006, FR-007 |
| A new name that makes a cut ambiguous re-evaluates the rows it joined | FR-005, FR-006 |
| Another user's decisions have no effect | FR-007 |
| Exact-match allocations train the model and make their category eligible; merchant and model ones do not | US3 1-2 |
| Precision scores manual allocations only, without the held-out description's copies | US3 3 |
| The model stage applies from 90%, whatever the measured precision | US3 4, FR-015 |
| Exact shows 100%, merchant 95 or 90, model its own figure, up to 100; existing merchant rows are updated | FR-012 to FR-014 |

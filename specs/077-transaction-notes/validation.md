# Validation: Transaction Notes

Recorded 2026-12-19.

## T030 Query review (DOT-002)

Separate pass over `BudgetReviewService.cs` (`NotesAsync`, row projection) and `TransactionNoteService.cs`.

| Check | Outcome |
|---|---|
| Query shape | One `AsNoTracking` notes query per list request, filtered by owner and the listed rows' keys and ids. Add reads one owner-scoped transaction; save reads one owner-scoped note. |
| Generated SQL | Captured from the integration tests: parameterised, owner filter first, `IN` lists per coverage. |
| Indexing | Unique `(OwnerUserId, Coverage, Key)` serves the owner and key filters; `TransactionId` is indexed. The `TransactionId` branch of the `OR` may read all of one owner's notes, which is a small set. |
| Round trips | No per-row lookups. |
| Large month | 2,201 rows (more values than SQL Server's 2,100 parameter limit) lists correctly: `A_very_large_month_still_lists_with_its_notes`. |
| Audit rows | None read, updated or deleted. |

Cascade paths: only `Transactions` cascades to `TransactionNotes`; the owner foreign key is `Restrict`, so there is one cascade path.

## T031 Migration review (OPS-001)

`20261219021527_TransactionNotes`: creates one table and two indexes and changes no existing data, so there is no data-loss risk and no backfill. Rollback is the generated `Down` (drops `TransactionNotes`, losing any notes added since). Audit table untouched. `Down` was reviewed, not executed.

## T032 Security review (SEC-001, SEC-003, SEC-004)

No findings.

- Both endpoints are in the authorised `/api/budget-review` group with the small body limit and the application's CSRF check.
- Every query filters by owner; another user's transaction is 404 and note is 409.
- Coverage, text and version are validated on the server; the text rule has a browser twin held by shared samples.
- Note text is not logged, tagged on metrics or repeated in errors (`Saves_are_counted_by_outcome_and_log_no_note_text`). The UI renders it as text.
- No secrets and no package changes.

## T033 UI compliance checklist

Lint and the style-guide results are from the final `affected-tests.mjs --run`. Screenshots of the note dialog (add and error states) were viewed in Light and Soft Dark.

| Item | Result |
|---|---|
| Tokens only | Pass (lint) |
| No layout borders or dividers; shadows only floating | Pass (lint, review) |
| Transitions and reduced motion | Pass (lint, style-guide) |
| Surface hierarchy | Pass (screenshots) |
| Existing primitives; none restyled ad hoc | Pass. New: radio group primitive and a `FloatingField` textarea variant |
| Cards | Pass: the list keeps `ListCard` and `CardHeader` |
| Selection tint | N/A |
| Tab strips | N/A |
| Charts | N/A |
| Stat cards | N/A |
| Floating labels | Pass: `Note` |
| Title Case / sentence case | Pass |
| Formatted number fields | N/A |
| Numeric right alignment | Pass (lint); no new numbers |
| Navigation behaviour unchanged | Pass |
| No pure black or white in Dark | Pass (style-guide) |
| Both themes verified | Pass (screenshots above) |
| WCAG 2.2 AA and contrast | Pass for the note states and list. Note: the existing primary button hover (`hover:opacity-90`) measures 4.08:1 in Light; not changed by this feature |
| Visible focus ring | Pass (style-guide) |
| Status not by colour alone | Pass: errors have icon and text |
| `fg-muted` use | Pass: not used |
| Accessibility beyond automation | Pass: note lines and row action have accessible names, covered by component tests |
| Lists: structure | Pass |
| Lists: pinned scrolling | Pass (style-guide pinned list) |
| Lists: edit buttons and states | Pass: `Feather` icon button for edit, last column |
| Lists: differences approved | Pass: only the 071 differences already in the plan; no delete button |

## T034 Save feedback and counter (SC-002)

- `Save` shows `Saving…` and disables as soon as it is pressed (`shows progress at once and cannot be saved twice or closed while saving`). Not separately timed in a browser.
- `clutch.budget_review.notes.outcomes` records added, conflict, edited and removed (`Saves_are_counted_by_outcome_and_log_no_note_text`) and has a description (`MetricDescriptionTests`).

## T035 Final run

See the latest entry in `specs/test-runs.json`.

# Contract: Validation Errors

Every failure is RFC 9457 ProblemDetails with an `errors` map, as the existing handlers produce.

## `GET /api/import-limits/upload`

Replaces `GET /api/import-limits/file-size`. Signed-in users; 401 otherwise.

```json
{ "maxFileSizeBytes": 10485760, "maxRowsPerImport": 10000 }
```

## Import header failure (new rule)

400, title "The import file could not be reviewed.", detail and `errors.file`:
"The header row must name every column, with up to 100 columns of 200 characters or fewer."

Triggered by more than 100 columns, a column name that is blank after trimming, or one over 200 characters after trimming. The browser shows the same message when the file is chosen.

## Browser import failures

Same status, detail and `errors` keys as `ImportReviewService.ToProblem` returns for that failure. A file that cannot be read in the browser: "The selected file could not be read."

## `POST /api/security/login`

400, title "The sign-in details are invalid.", before any account is looked for:

| Field | Condition | Message |
|---|---|---|
| `email` | Registration email rule fails | "Enter a valid email address of up to 256 characters." |
| `password` | Blank | "Enter your password." |
| `password` | Over 256 characters | "Use at most 256 characters." |

A wrong-typed value gets the `JsonBody` wrong-kind response. Unknown email, wrong password and lockout: unchanged 401.

The browser shows the same messages without the final full stop, as registration does.

## Wrong-typed values

400, title "The request has values of the wrong kind.", detail "Correct the named values and try again."

| Operation | Key | Message |
|---|---|---|
| `POST /api/import-reviews/{reviewId}/confirm` | `confirmPossibleDuplicates` | "Enter true or false." |
| `DELETE /api/mortgages/{id}` | `version` | "Enter a whole number." |
| `GET /api/accounts/{accountId}/transactions` | `pageSize` | "Enter a whole number." |
| `GET /api/accounts/{accountId}/import-status` | `reviewId` | "Enter text." |

An absent or empty query value is treated as absent.

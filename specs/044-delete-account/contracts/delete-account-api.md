# Contract: Delete Account API

`DELETE /api/accounts/{accountId:guid}`

- Authorisation: signed-in user; existing CSRF protection for unsafe methods.
- Request body: none (none is read).

| Status | When | Body |
|--------|------|------|
| 204 No Content | Deleted (steps in [../data-model.md](../data-model.md)) | none |
| 401 Unauthorized | Not signed in | ProblemDetails |
| 404 Not Found | Unknown id, another user's account, or already deleted | ProblemDetails, title `Account not found.` (same as `AccountService.AccountNotFound`) |
| 409 Conflict | An import for the account is Processing | ProblemDetails, title `The account cannot be deleted.`, detail `An import into this account is being processed. Try again when it has finished.` |
| 500 | Unexpected failure; nothing changed | Existing ProblemDetails handling, no internal detail |

A route value that is not a GUID does not match the route (404), as for the other account endpoints.

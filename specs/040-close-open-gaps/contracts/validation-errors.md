# Contract: Responses

## `POST /api/security/register` for a registered address

400, the existing title "The registration details are invalid." and detail, with `errors.email`: "An account with this email already exists." Any failing password rules are in `errors.password` of the same response.

## Target ids

400, existing title, detail and `errors.code`, plus:

| Operation | Key | Message |
|---|---|---|
| `DELETE /api/accounts/{accountId}/active-import-review` | `reviewId` | "Provide the exact review ID returned by import status." |
| `DELETE /api/assets/{id}/active-edit` | `editId` | "Provide the exact edit ID returned by edit status." |

## Duplicate names

Unchanged responses and messages. In the browser, the mortgage Name field shows "A mortgage with this name already exists".

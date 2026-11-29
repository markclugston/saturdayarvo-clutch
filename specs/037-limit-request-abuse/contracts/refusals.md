# Refusal Contracts

All bodies are `application/problem+json` in the existing ProblemDetails format.

## 429 Too Many Requests: `POST /api/security/login`, `POST /api/security/register`

Header `Retry-After: <seconds>` (whole seconds until the window resets, when known).

```json
{ "status": 429, "title": "Too many attempts.", "detail": "Too many attempts. Try again later." }
```

## 413 Payload Too Large: JSON endpoints (FR-006)

Unchanged shape from `RequestBodyLimit.cs`: `{ "status": 413, "title": "The request is too large." }`.

| Group | Limit |
|---|---|
| `/api/security` | 4,096 bytes |
| `/api/accounts` (account create, rename) | 16,384 bytes |
| `/api/category-nodes` | 16,384 bytes |
| `/api/accounts/{accountId}/available-balances` | 16,384 bytes |
| `/api/admin/import-limits` | 16,384 bytes |
| `/api/import-reviews/{reviewId}/confirm` | 16,384 bytes |

## Import upload `POST /api/accounts/{accountId}/import-reviews`

These responses are unchanged and now returned before the body is read: 404 account not found, 429 `RateLimitExceeded`, and 413 `FileSizeLimitExceeded` with a `file` error. The 413 now applies when the declared or received length is over `MaxFileSizeBytes` + 65,536 bytes.

## 400 anti-forgery

Unchanged shape. It is now also returned, before the body is read, when an API mutation has no `X-CSRF-TOKEN` header.

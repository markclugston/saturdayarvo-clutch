# Mortgage API Contract

All routes require authentication and use the existing ProblemDetails format, request body limit (`MortgageEndpoints.MaximumRequestBytes`) and CSRF handling. An account the user does not own answers exactly as an unknown one (404). Field rules and messages: `MortgageValidator.cs`, without `name` and `accountId`.

## `GET /api/accounts/{accountId}/mortgage`

`200`:

```json
{
  "accountId": "uuid",
  "openingBalance": 650000.00,          // number | null
  "duration": 360,                      // int | null
  "disbursalDate": "2023-11-29",        // yyyy-MM-dd | null
  "paymentFrequency": "Monthly",        // "Weekly" | "Fortnightly" | "Monthly" | null
  "interestRateChanges": [{ "newInterestRate": 6.49, "effectiveDate": "2023-11-29" }],
  "version": 1                          // int >= 0; 0 = never saved
}
```

All four detail values are null together (no details). `404` when the account is not the user's.

## `PUT /api/accounts/{accountId}/mortgage`

Body: `openingBalance`, `duration`, `disbursalDate`, `paymentFrequency`, `interestRateChanges` (as before, no `name`, no `accountId`) and `version` (required, the version last read; `0` for an account with no details).

| Status | When |
|---|---|
| `200` | Saved; body as `GET`, with the new version |
| `400` | Validation failed: `errors` keyed by field path, as today; missing `version` → `errors.version` |
| `404` | Account unknown or not the user's |
| `409` | `type` `/problems/mortgage-changed`: version differs, or a concurrent rate-change clash |

## `GET /api/mortgages`

The user's accounts with complete details (data-model.md), ordered by account description then id.

```json
[
  {
    "accountId": "uuid",
    "accountName": "Owner Occupier",    // the account description
    "openingBalance": 650000.00,
    "duration": 360,
    "disbursalDate": "2023-11-29",
    "paymentFrequency": "Monthly",
    "interestRateChanges": [{ "newInterestRate": 6.49, "effectiveDate": "2023-11-29" }],
    "version": 1
  }
]
```

## Removed

`POST /api/mortgages`, `PUT /api/mortgages/{id}`, `DELETE /api/mortgages/{id}`.

## Unchanged

`GET /api/mortgages/period-balances`.

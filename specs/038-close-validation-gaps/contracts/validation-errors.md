# Contract: Validation Errors

Error responses use the existing ProblemDetails shape (`src/Clutch.API/Api/ProblemDetails/`): `errors` maps a field key to its messages. Only the parts that change are listed here. The browser shows the same text on the matching field. Server messages end with a full stop and browser messages do not, as each side does today.

## Account description and currency

`POST /api/accounts`, `PATCH /api/accounts/{id}`. Status 400, key `description`, exactly one message:

| Rule | Message |
|---|---|
| Blank after trimming, or missing | Enter an account description |
| Longer than 200 characters | Enter a description of up to 200 characters |
| Contains an account or card number | Remove account and card numbers from the description |

`currencyCode` (create only) keeps "Select a supported currency." The browser shows "Select a currency" when none is chosen.

## Category name

`POST /api/category-nodes`, `PATCH /api/category-nodes/{id}`. The existing server messages are unchanged and the browser uses the same text:

| Rule | Status | Message on `name` |
|---|---|---|
| Blank after trimming, or more than 100 characters after trimming | 400 | Enter a name of 1 to 100 characters |
| Sibling has the same name, ignoring letter case (browser excludes the item being renamed) | 409 | Another item in the same place already has this name |

## Registration

`POST /api/security/register`. Status 400, title "The registration details are invalid.", and one message per failing rule:

| Key | Rule | Message |
|---|---|---|
| `email` | Missing, blank, more than 256 characters, not an address (`EmailAddressAttribute`), or containing a character outside Identity's `User.AllowedUserNameCharacters` | Enter a valid email address of up to 256 characters |
| `password` | Missing or fewer than 12 characters | Use at least 12 characters |
| `password` | More than 256 characters | Use at most 256 characters |
| `password` | No `A`–`Z` | Include an uppercase letter |
| `password` | No `a`–`z` | Include a lowercase letter |
| `password` | No `0`–`9` | Include a number |
| `password` | No character outside `A`–`Z`, `a`–`z`, `0`–`9` | Include a symbol |

The character classes are ASP.NET Core Identity's, read from `IdentityOptions`; the allowed email characters are read from `IdentityOptions.User`. The browser shows all failing password rules on the Password field.

Any `CreateAsync` failure after these checks, including an existing email, returns today's 400 "The account could not be created." with no `errors`. A request with an existing email and a failing password returns the same body as a new email with that failure.

Sign-in (`POST /api/security/login`) is unchanged: any invalid or wrong-typed value gives the existing 401 "The sign-in details are invalid."

## Maximum import file size

`GET /api/import-limits/file-size`. Requires a signed-in user (401 otherwise), and has no body.

```json
{ "maxFileSizeBytes": 10485760 }
```

The browser schema is `ImportFileSizeLimitSchema` in `src/clutch-web/src/lib/api/schemas.ts`. On the import page, a chosen file larger than the limit shows "Choose a file of up to {limit}" on the file field, where `{limit}` is formatted as KB or MB. The review cannot be created. If the request fails, the page does not check the size.

## Wrong-typed and malformed bodies

Applies to the mortgage, asset, available balance, account, category node and registration POST, PUT and PATCH endpoints.

- **Malformed** (not JSON, root not an object, invalid text): 400, title "The request body is invalid.", no `errors`.
- **Wrong-typed or unrepresentable value**: 400, title "The request has values of the wrong kind.", with one key per such field. Keys are camelCase JSON paths using the same keys as each endpoint's existing validation errors, e.g. `openingBalance` or `valuations[1].value`. Messages:

  | Expected | Message |
  |---|---|
  | Text (including dates and ids sent as text) | Enter text. |
  | Number | Enter a number. (also for numbers too large or too small to store, e.g. `1e400`) |
  | Whole number (e.g. `version`) | Enter a whole number. |
  | True or false | Enter true or false. |
  | List | Enter a list. |
  | Object (list item) | Enter an item. |

- Missing or `null` values are not type errors. The existing validators handle them as today.
- Property names match case-insensitively, the last repeat wins, and unknown names are ignored, as with binding today.
- When there are wrong-typed values, the response lists only those. Domain rules are checked once all types are right.

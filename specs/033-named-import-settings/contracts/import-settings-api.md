# Contract: Import Settings API

Endpoints in `src/Clutch.API/Api/Endpoints/ImportEndpoints.cs`. All require authentication; state changes require the anti-forgery token. Errors are ProblemDetails with an `errors` map.

## `GET /api/accounts/{accountId}/import-settings` (reshaped)

`200`:

```json
{
  "rememberedSettingId": "uuid | null",
  "settings": [
    { "id": "uuid", "name": "Bankwest", "isSystem": true, "mapping": { } }
  ]
}
```

- `settings`: system and the caller's own settings only. System first, then by name ascending, ignoring case.
- `mapping`: existing `ImportMapping` shape, or `null` when the stored values cannot be read.
- `404`: account missing or not owned.

## `DELETE /api/import-settings/{settingId}` (new)

| Status | `errors.code` | When |
|---|---|---|
| `204` | | Deleted |
| `403` | `SystemImportSetting` | System setting |
| `404` | `ImportSettingUnavailable` | Missing or another user's |

## `POST /api/accounts/{accountId}/import-reviews` (multipart, changed)

`file`, plus exactly one of:

| Form fields | Meaning |
|---|---|
| `settingId` | Saved setting; the server loads its values |
| `settingName` and `mapping` (JSON `ImportMapping`) | New settings |

Success response is unchanged.

| Status | `errors.code` | `errors` keys | When |
|---|---|---|---|
| `400` | | `settingId` | Neither or both forms, or a malformed ID |
| `400` | | `settingName`, mapping property names (`dateColumn`, `numberFormat`, …), existing `field` | Rules in data-model.md |
| `400` | | `mapping` | `mapping` is not readable JSON |
| `409` | `ImportSettingNameTaken` | `settingName` | Name already visible to the caller |
| `409` | `ImportSettingUnavailable` | `settingId` | Missing or another user's |
| `409` | `ImportSettingUnreadable` | `settingId` | Stored values cannot be read |

Existing file, row, limit and concurrency errors are unchanged. A saved setting that does not fit the file or currency returns the existing `400` keyed by the failing fields.

## `POST /api/import-reviews/{reviewId}/confirm` (changed)

- `200`: `{ "importedCount": 0, "completedAtUtc": "…" }`. `settingsSaved` is removed.
- `409` `ImportSettingNameTaken` (`errors.settingName`): nothing is saved and the review ends.

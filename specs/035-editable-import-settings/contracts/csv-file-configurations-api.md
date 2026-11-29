# Contract: CSV File Configurations API

Replaces the settings parts of `specs/033-named-import-settings/contracts/import-settings-api.md`. Endpoints in `src/Clutch.API/Api/Endpoints/ImportEndpoints.cs`. All require authentication; state changes require the anti-forgery token. Errors are ProblemDetails with an `errors` map.

## Renames (FR-019)

| Kind | Old | New |
|---|---|---|
| List path | `/api/accounts/{accountId}/import-settings` | `/api/accounts/{accountId}/csv-file-configurations` |
| Delete path | `/api/import-settings/{settingId}` | `/api/csv-file-configurations/{configurationId}` |
| Field or error key | `rememberedSettingId`, `settings`, `settingId`, `settingName` | `rememberedConfigurationId`, `configurations`, `configurationId`, `configurationName` |
| Error code | `ImportSettingNameTaken`, `ImportSettingUnavailable`, `ImportSettingUnreadable`, `SystemImportSetting` | `CsvFileConfigurationNameTaken`, `CsvFileConfigurationUnavailable`, `CsvFileConfigurationUnreadable`, `SystemCsvFileConfiguration` |

## `GET /api/accounts/{accountId}/csv-file-configurations`

`200`:

```json
{
  "rememberedConfigurationId": "uuid | null",
  "configurations": [
    { "id": "uuid", "name": "Bankwest", "isSystem": true, "version": 1, "mapping": { } }
  ]
}
```

Ordering, `mapping: null` and `404` as in 033. `version` is new.

## `DELETE /api/csv-file-configurations/{configurationId}`

| Status | `errors.code` | When |
|---|---|---|
| `204` | | Deleted |
| `403` | `SystemCsvFileConfiguration` | System configuration |
| `404` | `CsvFileConfigurationUnavailable` | Missing or another user's |

## `POST /api/accounts/{accountId}/import-reviews` (multipart, changed)

`file`, plus one of:

| Form fields | Meaning |
|---|---|
| `configurationId` | Saved configuration, unchanged; the server loads its values |
| `configurationName`, `mapping` | New user configuration |
| `configurationId`, `configurationName`, `mapping` | Changed from a system configuration: new user configuration |
| `configurationId`, `configurationVersion`, `configurationName`, `mapping` | Changed from a user configuration: update it in place |

`201` response adds `configurationId` (uuid): the configuration used or saved.

| Status | `errors.code` | `errors` keys | When |
|---|---|---|---|
| `400` | | `configurationId` | No form above matches, a malformed ID, or `configurationVersion` missing or malformed for a user configuration |
| `400` | | `configurationName`, mapping property names, existing `field` | Rules in [data-model.md](../data-model.md) |
| `400` | | `mapping` | `mapping` is not readable JSON |
| `409` | `CsvFileConfigurationNameTaken` | `configurationName` | Name visible to the caller on another configuration, or a system name |
| `409` | `CsvFileConfigurationUnavailable` | `configurationId` | Missing or another user's |
| `409` | `CsvFileConfigurationChanged` | `configurationId` | `configurationVersion` is not the stored version |
| `409` | `CsvFileConfigurationUnreadable` | `configurationId` | Unchanged saved configuration whose stored values cannot be read |

Every rejection, and every file, row, limit and concurrency error, saves nothing.

## `POST /api/import-reviews/{reviewId}/confirm`

As in 033, with `CsvFileConfigurationNameTaken` (`errors.configurationName`) for a review staged before deployment whose new name was taken.

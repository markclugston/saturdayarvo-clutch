# Data Model: Editable CSV File Configurations

Changes to `specs/033-named-import-settings/data-model.md`, where the entity is called `ImportSetting`. Everything not listed is unchanged apart from the renames below.

## Renames (FR-019)

| Kind | Old | New |
|---|---|---|
| Entity | `ImportSetting` | `CsvFileConfiguration` |
| Name rules | `ImportSettingName` | `CsvFileConfigurationName` |
| Table | `ImportSettings` | `CsvFileConfigurations` |
| Column | `ImportSettings.SettingsJson` | `CsvFileConfigurations.MappingJson` |
| Index | `IX_ImportSettings_OwnerUserId_Name` | `IX_CsvFileConfigurations_OwnerUserId_Name` |
| Check | `CK_ImportSettings_NonBlankName` | `CK_CsvFileConfigurations_NonBlankName` |
| Check | `CK_ImportSettings_SchemaVersion` | `CK_CsvFileConfigurations_SchemaVersion` |
| Primary key, FK to users | `PK_ImportSettings`, `FK_ImportSettings_*` | `PK_CsvFileConfigurations`, `FK_CsvFileConfigurations_*` |
| Column | `Accounts.ImportSettingId` | `Accounts.CsvFileConfigurationId` (index and FK renamed to match) |
| Column | `ImportReviews.ImportSettingId` | `ImportReviews.CsvFileConfigurationId` |
| Column | `ImportReviews.NewImportSettingName` | `ImportReviews.NewCsvFileConfigurationName` |
| Check | `CK_ImportReviews_ImportSettingSource` | `CK_ImportReviews_CsvFileConfigurationSource` |
| Audit event | `ImportSettingCreated`, `ImportSettingDeleted` | `CsvFileConfigurationCreated`, `CsvFileConfigurationDeleted` (new rows only) |
| Metrics | `clutch.import.setting_create.*`, `clutch.import.setting_delete.*` | `clutch.import.configuration_create.*`, `clutch.import.configuration_delete.*` |

Audit descriptions read "CSV file configuration {id} named {name} was …".

## CsvFileConfiguration (changed)

No longer immutable: a user configuration can be updated in place. A system configuration still cannot.

| Column | Type | Rules |
|---|---|---|
| `Version` | `int` | New. Required, default 1, EF concurrency token. Incremented by every update |

- `Update(name, schemaVersion, mappingJson)`: rejects a system configuration; validates as creation does; trims the name; increments `Version`. `Id`, `OwnerUserId` and `CreatedAtUtc` never change.
- Seed: Bankwest keeps its ID and values, with `Version` 1.

## ImportReview (renamed columns only)

- New reviews set `CsvFileConfigurationId` to the configuration used or saved, and never `NewCsvFileConfigurationName`.
- `NewCsvFileConfigurationName` stays for reviews staged before deployment; confirm handles them as in 033.

## Validation rules (UI and server, SEC-004)

033's rules apply to the renamed fields, with these changes:

| Field | Rules |
|---|---|
| Configuration selection | One of: a visible saved configuration, unchanged; or a name with complete values, optionally with the visible configuration they were changed from |
| Configuration version | Required when changes are made from a user configuration; must equal its stored `Version` |
| Configuration name | Unique among visible configurations ignoring case and surrounding spaces, except the user configuration being updated; system names are reserved (FR-013) |
| Step 2 complete (UI) | Non-blank name and every value required by the amount layout (FR-008) |

The server validates the selection, name and values, then parses the file, before any write.

## Transitions

### Review creation with a changed configuration

Inside the existing review transaction, after the file parses and before the import lease is taken:

| Changed from | Action |
|---|---|
| Nothing, or a system configuration | Reject as name taken if a visible configuration has it, or the unique index is violated; else insert a user configuration and audit `CsvFileConfigurationCreated` |
| A user configuration | Reject as unavailable if missing or not owned; reject as changed if `Version` differs or the save hits a concurrency conflict; reject as name taken as above, excluding itself; if name and values equal the stored ones, write nothing; else update it and audit `CsvFileConfigurationUpdated` |

- The review's `CsvFileConfigurationId` is the saved configuration's ID.
- Any later failure in the transaction (lease taken, save failure) rolls the configuration write back.
- Rejections are audited like other rejected reviews, with the error codes in [contracts/csv-file-configurations-api.md](contracts/csv-file-configurations-api.md) or `InvalidMapping`.
- Create and update record `clutch.import.configuration_create.*` or the new `clutch.import.configuration_update.*` metrics.

### Confirm

Unchanged from 033 for a review with `CsvFileConfigurationId`: lock, then remember the ID, or `null` if the configuration was deleted.

### Delete

Unchanged. The configuration row is locked before the account row in both delete and review creation.

## Audit events

| Event code | Description |
|---|---|
| `CsvFileConfigurationUpdated` | New. Configuration ID and name, with the old name when renamed |

## Migration `EditableCsvFileConfigurations`

1. Rename the table, columns, primary key, foreign keys, index and check constraints in the Renames table (`sp_rename`; check constraints by drop and add with the same definition, which moves no data).
2. Add `CsvFileConfigurations.Version int NOT NULL DEFAULT 1`.

- **Data loss**: none. Every row, ID, account reference and review reference is kept.
- **Deployment**: the previous application version cannot run against the renamed schema, so stop it before migrating and deploy API and web client together.
- **Rollback**: `Down` drops `Version` and reverses every rename. Updates made by this version are kept; only version numbers are lost. Audit rows keep whichever codes they were written with.

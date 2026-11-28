# Data Model: Named Import Settings

## ImportSetting (new, table `ImportSettings`)

Immutable once created.

| Column | Type | Rules |
|---|---|---|
| `Id` | `uniqueidentifier` | Primary key, set by the application |
| `OwnerUserId` | `nvarchar(450)` null | FK to users, restrict delete; `null` = system setting |
| `Name` | `nvarchar(100)` | Required, stored trimmed, collation `Latin1_General_100_CI_AS`, non-blank check |
| `SchemaVersion` | `int` | Greater than 0 (`ImportMappingSettingsSerializer.CurrentSchemaVersion`) |
| `SettingsJson` | `nvarchar(max)` | Serialized `ImportMapping` |
| `CreatedAtUtc` | `datetimeoffset` | Required |

- Unique index `IX_ImportSettings_OwnerUserId_Name` on (`OwnerUserId`, `Name`), with no filter (`HasFilter(null)`), so system names are unique too.
- The index cannot compare a user name with a system name. The application checks every name against all settings the user can see.
- A later migration that adds a system setting must handle users already using that name.

### Seed (model `HasData`)

`Id` `6f0d8c0e-2b1a-4c55-9d53-0a6b4f0b7a11`, owner `null`, schema version 1, `CreatedAtUtc` `2026-11-29T00:00:00Z`. Name and `SettingsJson` are exactly as under Seed Data in [spec.md](spec.md).

## Account (changed)

| Column | Type | Rules |
|---|---|---|
| `ImportSettingId` | `uniqueidentifier` null | FK to `ImportSettings`, `ON DELETE SET NULL` (FR-015), indexed; `null` = nothing remembered |

## ImportReview (changed)

`SchemaVersion` and `MappingJson` stay as the snapshot of the values reviewed.

| Column | Type | Rules |
|---|---|---|
| `ImportSettingId` | `uniqueidentifier` null | Saved setting reviewed. No FK, so deletion does not touch reviews |
| `NewImportSettingName` | `nvarchar(100)` null | Trimmed name of settings to create on confirm |

- Check `CK_ImportReviews_ImportSettingSource`: at least one of the two is `null`.
- A new review has exactly one of them. Reviews created before the migration have neither.
- Ending a review elsewhere clears both with the mapping.

## AccountImportSettings (removed)

Table and entity are dropped without copying data (FR-016).

## Validation rules (UI and server, SEC-004)

| Field | Rules |
|---|---|
| Setting selection | Exactly one of: a visible, readable saved setting; or a name with complete values |
| Setting name | Required after trim; at most 100 characters; no financial identifier (the account description rule); unique among visible settings ignoring case |
| Required values | `dateColumn`, `descriptionColumn`, `dateFormat`, `amountMode`, `numberFormat` present |
| Date format, amount mode fields | Existing `ImportMappingValidator` rules |
| Direction values | Existing rules, plus no financial identifier |
| Columns | Within the file's header; no column used twice (existing) |
| Number format | Supported by the account currency (existing parser rule) |

The server reports every failing field it can determine at that stage; column range is known only once the header is read.

## Transitions

### Confirm (inside the existing confirm transaction, after the duplicate check)

| Review source | Action |
|---|---|
| New name | Reject as name taken if a visible setting has it, or the unique index is violated; otherwise insert the setting, audit it and remember it |
| Saved ID | Lock a user-owned setting with a no-op update; remember the ID if the row is that one or a system setting, else remember `null` |
| Neither | Invalid staged data (existing handling) |

- The setting row is written or locked before the account row is saved. Delete takes the locks in the same order, which avoids deadlock.
- A rejected or failed confirm rolls back, so no setting is created and the remembered setting is unchanged (FR-009).

### Delete

One `SaveChanges`: remove the owned setting and add its audit row; the foreign key blanks remembering accounts. A setting already removed by another request is reported as not found.

## Audit events

| Event code | Description |
|---|---|
| `ImportSettingCreated` | Setting ID and name |
| `ImportSettingDeleted` | Setting ID and name |

## Migration `NamedImportSettings`

1. Create `ImportSettings` and its index; insert Bankwest.
2. Add `Accounts.ImportSettingId`, index and foreign key.
3. Add the two `ImportReviews` columns and the check constraint.
4. Drop `AccountImportSettings`.

- **Data loss**: step 4 is intentional (FR-016). No backfill.
- **Deployment**: the previous application version cannot run after step 4, so stop it before migrating.
- **Rollback**: `Down` drops the new objects and recreates an empty `AccountImportSettings`. User settings are lost, and discarded ones return only from a database backup taken before deployment.

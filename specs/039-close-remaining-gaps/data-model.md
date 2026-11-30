# Data Model: Close Remaining Validation Gaps

## CategoryNode

| Field | Change | Constraints |
|---|---|---|
| `NameKey` | New | Required, `nvarchar(100)`, collation `Latin1_General_100_BIN2`. Each character of `Name` upper-cased with the invariant culture, except the long s (U+017F); set whenever `Name` is set. |
| `Name` | Unchanged | No longer part of a unique index. |

- Unique index `(OwnerUserId, ParentId, Name)` is replaced by `(OwnerUserId, ParentId, NameKey)`.
- Equal keys are what "differ only by letter case" means: the service compares sibling names by key, and storage enforces it (FR-010).

## Migration `CategoryNameKey`

- Up: add `NameKey` as nullable, fill it from `Name`, make it required, swap the index.
- Backfill: set in the migration, one character at a time, keeping U+0131, U+0390 and U+03B0 as typed. A test over every character of the basic plane shows names with different keys never share a backfilled one.
- A character SQL Server does not upper-case (for example a letter outside the basic plane) stays as typed in an existing row's key. The service still compares such names by their computed keys.
- Down: restore the old index and drop the column. It fails, changing nothing, if siblings that only the new rule allows exist; rename one of each such pair first.

## Import upload limits

Existing `ImportLimitSettings`. `MaxRowsPerImport` joins `MaxFileSizeBytes` in what any signed-in user may read.

# Data Model: Close Open Gaps

## Name keys

| Entity | New field | Unique index |
|---|---|---|
| `Mortgage` | `NameKey` | `(OwnerUserId, NameKey)` replaces `(OwnerUserId, Name)` |
| `CsvFileConfiguration` | `NameKey` | `(OwnerUserId, NameKey)`, unfiltered, replaces `(OwnerUserId, Name)` |

- Type, collation and value: as `CategoryNode.NameKey` in `specs/039-close-remaining-gaps/data-model.md`; set whenever `Name` is set.
- `Name` keeps its collation, which still orders the configuration list.
- A user's name must also differ from every system configuration's; the service checks it, as today.

## Migration `NameKeys`

- Up, per table: add `NameKey` as nullable, backfill with the expression of migration `CategoryNameKey` (which covers the seeded system configuration), make it required, create the new index, drop the old one.
- Existing names were unique under a looser comparison, so keys cannot collide.
- Down: restore the old indexes first, then drop the columns. It fails, changing nothing, while names only the new rule allows exist; rename one of each such pair first.

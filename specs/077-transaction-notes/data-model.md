# Data Model: Transaction Notes

Behaviour: [spec.md](spec.md). Matching uses the keys `Transaction` already stores (`src/Clutch.API/Domain/Transactions/Transaction.cs`).

## TransactionNote (table `TransactionNotes`)

| Field | Type | Constraints |
|---|---|---|
| `Id` | `uniqueidentifier` | Primary key |
| `OwnerUserId` | `nvarchar(450)` | Required; foreign key to the Identity user, as `Assets.OwnerUserId` |
| `Coverage` | `nvarchar(16)` (enum as string) | Required; `Description`, `Merchant` or `Transaction` |
| `Key` | `nvarchar(200)`, key collation of `Transactions.DescriptionKey` | Required. `Description`: the description key; `Merchant`: the merchant key; `Transaction`: the transaction's `Id` in `D` format |
| `TransactionId` | `uniqueidentifier`, nullable | Set only when `Coverage = Transaction`; foreign key to `Transactions.Id`, cascade delete (spec edge case: deleted with its transaction) |
| `Text` | `nvarchar(500)` | Required; stored trimmed, 1–500 characters (FR-007) |
| `Version` | `int` | Starts at 1; increases by 1 on each edit; compared on edit and remove (FR-010) |
| `CreatedAtUtc` | `datetimeoffset` | Required |
| `UpdatedAtUtc` | `datetimeoffset` | Required |

**Indexes and checks**

- Unique `(OwnerUserId, Coverage, Key)`: at most one note per coverage and key (FR-005); a duplicate add is refused as a conflict (FR-010).
- Check: `TransactionId` is not null exactly when `Coverage = 'Transaction'`.
- No foreign key from `Key` to transactions: `Description` and `Merchant` notes outlive the transactions they cover (spec edge case).
- If the owner and transaction foreign keys together form multiple cascade paths on SQL Server, the owner key uses no cascade; the query review settles this.

## Relationships

- Transaction → notes covering it (read only, never stored on the transaction):
  - `Coverage = Description` and `Key = transaction.DescriptionKey`, when that key is not empty;
  - `Coverage = Merchant` and `Key = transaction.MerchantKey`, when not null (exact key, never families, FR-004);
  - `Coverage = Transaction` and `TransactionId = transaction.Id`.
- Display order: `Description` or `Transaction` first, then `Merchant` (FR-005).

## Coverage offered for a transaction

| Transaction keys | Offered |
|---|---|
| `DescriptionKey` null (not yet keyed) | none (no `Add Note`) |
| `DescriptionKey` empty | `Transaction` |
| `DescriptionKey` not empty, `MerchantKey` null | `Description` |
| both present | `Description` (initial), `Merchant` |

A coverage already holding a note for this transaction's key is edited, not added again.

## State transitions

- **Add** (no note for coverage and key) → note at `Version` 1.
- **Edit** (version matches, text valid) → text replaced, `Version` + 1. Coverage never changes (FR-006).
- **Remove** (version matches, text blank after trimming) → row deleted.
- **Refused** (version differs, note gone, or a note already exists on add) → 409, nothing changed.

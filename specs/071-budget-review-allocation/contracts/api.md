# API Contract: Budget Review

All endpoints: `RequireAuthorization`, tag `Budget`, owner from `ClaimTypes.NameIdentifier` (401 when
absent), CSRF as for other writes, errors as ProblemDetails with field-keyed `errors`. Amounts are
invariant decimal strings (as `TransactionListItem.Amount`). Field rules: [../data-model.md](../data-model.md).

## GET `/api/budget-review?month=yyyy-MM`

Month summary: every category node of the owner with its totals and budget, plus Unallocated.

```json
{
  "month": "2026-11",
  "unallocated": { "total": "210.00", "count": 4 },
  "categories": [
    {
      "id": "guid", "parentId": "guid|null", "name": "Groceries", "depth": 1,
      "ownTotal": "0", "ownCount": 0,
      "total": "1432.20", "count": 17,
      "budget": "1600.00|null"
    }
  ]
}
```

- `categories` in tree order (as `GET /api/category-nodes`), including nodes with zero totals (FR-004).
- 400 `month` when missing or invalid.

## GET `/api/budget-review/transactions?month=yyyy-MM&category={guid|unallocated}`

Outgoing transactions in the month allocated to the category or any descendant (FR-013), or with no
category for `unallocated`. Newest first (date, then sequence descending).

```json
{
  "items": [
    {
      "id": "guid", "transactionDate": "2026-11-14", "description": "WOOLWORTHS 1234",
      "amount": "56.40", "accountDescription": "Everyday",
      "categoryId": "guid|null"
    }
  ]
}
```

- The client builds the allocation path from `categoryId` and the month summary.
- 400 `month` or `category` when invalid; 404 when the category is not the owner's.

## PUT `/api/budget-review/allocations`

Allocate one or more transactions to one destination, all or none (FR-014, FR-015).

```json
{ "transactionIds": ["guid", "..."], "categoryId": "guid|null" }
```

- `categoryId: null` means Unallocated.
- Ids per the allocation request rules in data-model.md; request body limit `RequestBodyLimit.AllocationRequestBytes` (32 KiB).
- 200 `{ "changed": 3, "unchanged": 1 }` — unchanged = already in the destination (no audit row).
- 400 `transactionIds` (missing, empty, over 500, duplicates, wrong type) or `categoryId` (wrong type).
- 404 `categoryId` "The category does not exist or is not available to this user." (deleted or not owned).
- 404 with `errors["transactionIds"]` listing each id that does not exist or is not the owner's,
  as "Transaction {id} does not exist or is not available to this user." Nothing is changed (FR-022).

## PUT `/api/budget-review/budgets/{categoryId:guid}/{month}`

Set or change the category's budget for the month (FR-008a).

```json
{ "amount": "1600.00" }
```

- 200 `{ "categoryId": "guid", "month": "2026-11", "amount": "1600.00" }`.
- 400 `amount` per the budget amount rules; 400 `month` invalid; 404 category not the owner's.
- Unallocated has no id, so a budget for it cannot be addressed; `unallocated` in the path is 404 (FR-020).

## DELETE `/api/budget-review/budgets/{categoryId:guid}/{month}`

Clear the budget. 204 whether or not one existed; 400 `month`; 404 category not the owner's.

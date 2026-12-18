# Quickstart: Account Available Balances

Run from the repository root. Integration tests need Docker (SQL Server fixture, `.specify/docs/code-index.md`).

```powershell
dotnet build
dotnet test tests/Clutch.API.Tests --filter "FullyQualifiedName~AvailableBalance"
```

Expect: `AvailableBalanceValidatorTests` cover every row of the validation table in [contracts/available-balances.md](contracts/available-balances.md), including zero, negative, JPY decimals and the UTC+14 boundary. `AvailableBalanceTests` (integration) show: create then list newest first; duplicate date → 400 `balanceDate`; another user's account or entry → 404; delete → 204 then 404; one `AvailableBalanceCreate` and one `AvailableBalanceDelete` audit row; migration applies and the unique index exists.

```powershell
cd src/clutch-web; npm run lint; npm run typecheck; npm test
```

Expect: `FormattedNumberField` tests keep `-` only with `allowNegative` and only first; `AvailableBalanceForm.test.tsx` covers save, cleared inputs, each field error and mapped server errors (stories 1, edge cases); `AvailableBalancesList.test.tsx` covers headers, cells, delete confirm/cancel/already gone, toast, loading, failure and empty states (story 2).

```powershell
cd src/clutch-web; npm run test:e2e; npm run test:e2e:style-guide
```

Expect: the account details page with both new cards passes axe, focus and pinned-list checks in both themes; the Available Balances list is in `pinnedLists`; at narrow width the cards stack in reading order.

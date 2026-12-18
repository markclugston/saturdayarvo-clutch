# Quickstart: Savings System Asset

Before migrating a database with existing assets, confirm no duplicates (expect no rows):

```sql
SELECT OwnerUserId, UPPER(LTRIM(RTRIM(Name))) AS Name, COUNT(*) FROM Assets
GROUP BY OwnerUserId, UPPER(LTRIM(RTRIM(Name))) HAVING COUNT(*) > 1 OR UPPER(LTRIM(RTRIM(Name))) = N'SAVINGS';
```

From the repository root:

```powershell
dotnet build
dotnet test --filter "FullyQualifiedName~Assets|FullyQualifiedName~Dashboard"
dotnet test
.\.specify\tools\test-seed-data.ps1
```

From `src/clutch-web`:

```powershell
npm run lint
npm run typecheck
npx vitest run src/features/assets src/lib
npm run test
npm run test:e2e:style-guide -- -g "assets"
npm run test:e2e:integration -- -g "assets|dashboard"
```

## Expected Outcomes

| Scenario | Check |
|----------|-------|
| Each spec edge case | `Savings.Calculate` returns the hand-worked amount to the cent (unit tests, SC-001). |
| User Story 1 accounts | Savings $3,500.00 first in the list; AUD total includes it once (integration and component tests). |
| No accounts, no assets | One AUD Savings row at $0.00, no date line, AUD total $0.00; no empty-state message. |
| Two currencies | One Savings row and one total per currency; never combined. |
| Other user's accounts | Never counted (integration test). |
| Balance or available amount added, account deleted | Next list read reflects it. |
| Savings row | No Edit or Delete button; `System` chip announced as "System asset calculated from your accounts"; axe passes in both themes. |
| PUT, DELETE, `/edits` with any id not a stored asset | 404 `AssetNotFound`; nothing changes (SC-003). |
| Name "savings", " SAVINGS ", "House" when "house" exists | 400 on `name` with the data-model message, in browser and server; parity samples in `src/test/assetNameSamples.json` pass in both (SC-004). |
| Edit with own unchanged name | Saved. |
| Concurrent creates with the same name | One 201, one 400 on `name`. |
| Dashboard with User Story 4 data | Total Assets $13,500.00, Total Liabilities $460,200.00; all existing `NetPositionTests` and `CashAtBankDeltaTests` pass unchanged (SC-005). |
| Migration | Up then Down then Up succeeds on the SQL Server fixture; index `IX_Assets_OwnerUserId_NameKey` present. |

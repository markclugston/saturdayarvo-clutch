# Quickstart: Delete Account

From the repository root:

```powershell
dotnet build
dotnet test --filter "FullyQualifiedName~DeleteAccount|FullyQualifiedName~AccountMetrics"
dotnet test
```

From `src/clutch-web`:

```powershell
npm run lint
npm run typecheck
npx vitest run src/features/accounts src/App.test.tsx
npm run test
npx playwright test --config playwright.integration.config.ts e2e/accounts-delete.spec.ts
npm run test:e2e:style-guide -- -g "Account"
```

Integration and journey tests need Docker and the .NET SDK.

## Expected Outcomes

| Scenario | Check |
|----------|-------|
| Button | Red, trash icon, "Delete Account", far right of the Save line, also when wrapped (FR-001). |
| Cancel / Escape | Dialog closes, focus on Delete Account, account and data unchanged (FR-003). |
| Confirm | 204; accounts list shown without the account; no transactions, available balances or import reviews remain for it; one `AccountDelete` audit row (FR-004, FR-009, FR-011). |
| Linked mortgages | Every linked mortgage has no account, a version one higher, other values unchanged (FR-005). |
| Import Processing | 409 with the reason in the dialog; nothing changed (FR-008). |
| Other user's or deleted account | 404; nothing changed (FR-007). |
| Failure mid-way | Forced failure after unlinking rolls back everything (FR-006, SC-004). |
| Busy | "Deleting…", second click impossible (FR-010). |
| Both themes | Style-guide axe checks pass for Account Details and the open dialog. |

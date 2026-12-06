using System.Data;
using System.Globalization;
using Clutch.API.Api.ProblemDetails;
using Clutch.API.Application.Accounts;
using Clutch.API.Domain.Assets;
using Clutch.API.Domain.Audit;
using Clutch.API.Domain.Shared;
using Clutch.API.Infrastructure.Persistence;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace Clutch.API.Application.Assets;

// Logs carry ids and status codes only: names, descriptions and values are financial data.
public sealed class AssetService(
    AppDbContext dbContext,
    AccountService accountService,
    TimeProvider timeProvider,
    ILogger<AssetService> logger)
{
    private const string NameIndexName = "IX_Assets_OwnerUserId_NameKey";
    private const string IncomeAccountKeyName = "FK_AssetIncomeAccounts_Accounts_AccountId";
    private const string ExpenseAccountKeyName = "FK_AssetExpenseAccounts_Accounts_AccountId";

    public async Task<AssetListResponse> ListAsync(
        string ownerUserId,
        CancellationToken cancellationToken)
    {
        // One query: each latest value is an index seek on (AssetId, ValuationDate DESC).
        var rows = await dbContext.Assets
            .AsNoTracking()
            .Where(asset => asset.OwnerUserId == ownerUserId)
            .OrderBy(asset => asset.CreatedAtUtc)
            .ThenBy(asset => asset.Id)
            .Select(asset => new
            {
                asset.Id,
                asset.Name,
                asset.Description,
                asset.CurrencyCode,
                Value = asset.Valuations
                    .OrderByDescending(valuation => valuation.ValuationDate)
                    .Select(valuation => valuation.Value)
                    .First(),
                ValuationDate = asset.Valuations
                    .OrderByDescending(valuation => valuation.ValuationDate)
                    .Select(valuation => valuation.ValuationDate)
                    .First(),
            })
            .ToListAsync(cancellationToken);

        // Savings rows come first and are the only way account money reaches a total (050 FR-004).
        var savings = Savings.Calculate(await SavingsAccountsAsync(ownerUserId, cancellationToken));
        var items = savings
            .Select(line => new AssetListItemResponse(
                null,
                true,
                Savings.Name,
                null,
                line.CurrencyCode,
                new LatestValuationResponse(
                    line.Amount,
                    line.AsOf is { } asOf ? AssetDates.Format(asOf) : null)))
            .Concat(rows.Select(row => new AssetListItemResponse(
                row.Id,
                false,
                row.Name,
                row.Description,
                row.CurrencyCode,
                new LatestValuationResponse(row.Value, AssetDates.Format(row.ValuationDate)))))
            .ToList();

        var totals = items
            .GroupBy(item => item.CurrencyCode, StringComparer.Ordinal)
            .OrderBy(group => group.Key, StringComparer.Ordinal)
            .Select(group => new CurrencyTotalResponse(
                group.Key,
                FormatTotal(group.Sum(item => item.LatestValuation.Value), group.Key)))
            .ToList();

        return new AssetListResponse(items, totals);
    }

    // One query: each account's latest balance and latest available amount, whatever its history.
    private async Task<List<SavingsAccount>> SavingsAccountsAsync(
        string ownerUserId,
        CancellationToken cancellationToken)
    {
        // The latest date anywhere in the world (UTC+14), as AssetValidator allows (050 research R1).
        var latest = DateOnly.FromDateTime(timeProvider.GetUtcNow().AddHours(14).UtcDateTime);
        // Single values, so each is a correlated TOP(1) seek by account. Selecting a row instead
        // makes EF rank every account's history, other owners' included, before joining.
        return await dbContext.Accounts
            .AsNoTracking()
            .Where(account => account.OwnerUserId == ownerUserId)
            .Select(account => new SavingsAccount(
                account.CurrencyCode,
                dbContext.Transactions
                    .Where(transaction => transaction.AccountId == account.Id
                        && transaction.Balance != null
                        && transaction.TransactionDate <= latest)
                    .OrderByDescending(transaction => transaction.TransactionDate)
                    .ThenByDescending(transaction => transaction.Sequence)
                    .Select(transaction => transaction.Balance)
                    .FirstOrDefault(),
                dbContext.Transactions
                    .Where(transaction => transaction.AccountId == account.Id
                        && transaction.Balance != null
                        && transaction.TransactionDate <= latest)
                    .OrderByDescending(transaction => transaction.TransactionDate)
                    .Select(transaction => (DateOnly?)transaction.TransactionDate)
                    .FirstOrDefault(),
                dbContext.AccountAvailableBalances
                    .Where(balance => balance.AccountId == account.Id && balance.BalanceDate <= latest)
                    .OrderByDescending(balance => balance.BalanceDate)
                    .Select(balance => (decimal?)balance.Amount)
                    .FirstOrDefault(),
                dbContext.AccountAvailableBalances
                    .Where(balance => balance.AccountId == account.Id && balance.BalanceDate <= latest)
                    .OrderByDescending(balance => balance.BalanceDate)
                    .Select(balance => (DateOnly?)balance.BalanceDate)
                    .FirstOrDefault()))
            .ToListAsync(cancellationToken);
    }

    // The detail an edit lease returns; there is no endpoint that reads an asset by id.
    public async Task<AssetDetailResponse?> GetDetailAsync(
        string ownerUserId,
        Guid assetId,
        CancellationToken cancellationToken)
    {
        var asset = await dbContext.Assets
            .AsNoTracking()
            .Include(item => item.Valuations)
            .Include(item => item.IncomeAccounts)
            .ThenInclude(entry => entry.Descriptions)
            .Include(item => item.ExpenseAccounts)
            .ThenInclude(entry => entry.Descriptions)
            .AsSplitQuery()
            .SingleOrDefaultAsync(
                item => item.Id == assetId && item.OwnerUserId == ownerUserId,
                cancellationToken);
        return asset is null ? null : AssetDetailResponse.From(asset);
    }

    public async Task<AssetDetailResponse> CreateAsync(
        string ownerUserId,
        AssetCandidate candidate,
        CancellationToken cancellationToken)
    {
        var started = AssetMetrics.Start();
        var outcome = "failure";
        try
        {
            var result = AssetValidator.Validate(candidate, timeProvider);
            var errors = new Dictionary<string, string>(result.Errors);
            await CheckNameAsync(ownerUserId, candidate.Name, null, errors, cancellationToken);
            if (result.Value is not { } valid || errors.Count > 0)
            {
                outcome = "invalid";
                throw AssetProblems.Invalid(errors);
            }

            // A new asset has no stored valuations, so any supplied id is unknown.
            var diff = AssetValuationDiff.Compare([], valid.Valuations);
            if (diff.Errors.Count > 0)
            {
                outcome = "invalid";
                throw AssetProblems.Invalid(diff.Errors);
            }

            var strategy = dbContext.Database.CreateExecutionStrategy();
            var created = await strategy.ExecuteAsync(async () =>
            {
                dbContext.ChangeTracker.Clear();
                var now = timeProvider.GetUtcNow();
                var asset = Asset.Create(ownerUserId, valid, now);
                dbContext.Assets.Add(asset);
                dbContext.Audits.Add(new Audit(
                    ownerUserId,
                    now,
                    "AssetCreate",
                    AssetAuditText.Created(asset.Id, DetailsOf(asset), AuditValuations(asset.Valuations))));
                // One SaveChanges is one transaction: asset, valuations and audit row together.
                try
                {
                    await dbContext.SaveChangesAsync(cancellationToken);
                }
                catch (DbUpdateException exception) when (IsNameViolation(exception))
                {
                    // Another save took the name after the check.
                    outcome = "invalid";
                    throw DuplicateName();
                }

                return asset;
            });

            outcome = "success";
            logger.LogInformation("Asset {AssetId} was created.", created.Id);
            return AssetDetailResponse.From(created);
        }
        catch (ApiProblemException exception)
        {
            logger.LogInformation("An asset create was rejected with status {StatusCode}.", exception.StatusCode);
            throw;
        }
        finally
        {
            AssetMetrics.RecordSave("create", outcome, started);
        }
    }

    public async Task<AssetDetailResponse> SaveAsync(
        string ownerUserId,
        Guid assetId,
        Guid? editId,
        AssetCandidate candidate,
        CancellationToken cancellationToken)
    {
        var started = AssetMetrics.Start();
        var outcome = "failure";
        try
        {
            // Validate before any write, so a rejected Save leaves the edit untouched.
            var result = AssetValidator.Validate(candidate, timeProvider);
            var errors = new Dictionary<string, string>(result.Errors);
            if (editId is null || editId == Guid.Empty)
            {
                errors["editId"] = "Provide the edit being saved";
            }

            if (result.Value is not { } valid || errors.Count > 0)
            {
                outcome = "invalid";
                // A rejected Save names every failing field, a used name among them.
                await CheckNameAsync(ownerUserId, candidate.Name, assetId, errors, cancellationToken);
                throw AssetProblems.Invalid(errors);
            }

            var strategy = dbContext.Database.CreateExecutionStrategy();
            var saved = await strategy.ExecuteAsync(async () =>
            {
                dbContext.ChangeTracker.Clear();
                await using var transaction = await dbContext.Database.BeginTransactionAsync(
                    IsolationLevel.ReadCommitted,
                    cancellationToken);
                if (!await dbContext.LockAssetAsync(ownerUserId, assetId, cancellationToken))
                {
                    outcome = "not_found";
                    throw AssetProblems.NotFound();
                }

                var now = timeProvider.GetUtcNow();
                outcome = await ClaimEditAsync(assetId, editId!.Value, now, cancellationToken);
                if (outcome != "success")
                {
                    throw outcome switch
                    {
                        "ended" => AssetProblems.EditEnded(),
                        "expired" => AssetProblems.EditExpired(),
                        _ => AssetProblems.EditChanged(),
                    };
                }

                outcome = "failure";
                var asset = await dbContext.Assets
                    .Include(item => item.Valuations)
                    .Include(item => item.IncomeAccounts)
                    .ThenInclude(entry => entry.Descriptions)
                    .Include(item => item.ExpenseAccounts)
                    .ThenInclude(entry => entry.Descriptions)
                    .AsSplitQuery()
                    .SingleAsync(item => item.Id == assetId, cancellationToken);
                var diff = AssetValuationDiff.Compare(asset.Valuations, valid.Valuations);
                var rejected = new Dictionary<string, string>(diff.Errors);
                if (!string.Equals(valid.Currency.Code, asset.CurrencyCode, StringComparison.Ordinal))
                {
                    rejected["currencyCode"] = Asset.CurrencyFixedMessage;
                }

                await CheckNameAsync(ownerUserId, valid.Name, assetId, rejected, cancellationToken);
                await CheckAccountsAsync(ownerUserId, valid.CashFlowRules, rejected, cancellationToken);
                if (rejected.Count > 0)
                {
                    outcome = "invalid";
                    // Leaving without a commit rolls the claim back: the edit stays active.
                    throw AssetProblems.Invalid(rejected);
                }

                var before = DetailsOf(asset);
                var removed = AuditValuations(diff.Removed);
                asset.Update(valid);
                if (valid.CashFlowRules is { } rules)
                {
                    asset.SetCashFlowRules(rules);
                }

                foreach (var valuation in diff.Removed)
                {
                    asset.RemoveValuation(valuation);
                }

                var added = diff.Added
                    .Select(item => asset.AddValuation(item.Value, item.ValuationDate))
                    .ToList();
                dbContext.Audits.Add(new Audit(
                    ownerUserId,
                    now,
                    "AssetUpdate",
                    AssetAuditText.Updated(asset.Id, before, DetailsOf(asset), AuditValuations(added), removed)));
                try
                {
                    await dbContext.SaveChangesAsync(cancellationToken);
                }
                catch (DbUpdateException exception) when (IsNameViolation(exception))
                {
                    outcome = "invalid";
                    throw DuplicateName();
                }
                catch (DbUpdateException exception) when (IsDeletedAccount(exception))
                {
                    // A linked account was deleted after the check: look again to name its entries.
                    // EF rolled the failed save back to its savepoint, so the transaction can read.
                    var gone = new Dictionary<string, string>();
                    await CheckAccountsAsync(ownerUserId, valid.CashFlowRules, gone, cancellationToken);
                    if (gone.Count == 0)
                    {
                        throw;
                    }

                    outcome = "invalid";
                    throw AssetProblems.Invalid(gone);
                }

                await transaction.CommitAsync(cancellationToken);
                return asset;
            });

            outcome = "success";
            logger.LogInformation("Asset {AssetId} was saved by edit {EditId}.", assetId, editId);
            return AssetDetailResponse.From(saved);
        }
        catch (ApiProblemException exception)
        {
            logger.LogInformation(
                "Asset {AssetId} save was rejected with status {StatusCode}.",
                assetId,
                exception.StatusCode);
            throw;
        }
        finally
        {
            AssetMetrics.RecordSave("update", outcome, started);
        }
    }

    public async Task DeleteAsync(
        string ownerUserId,
        Guid assetId,
        CancellationToken cancellationToken)
    {
        var started = AssetMetrics.Start();
        var outcome = "failure";
        try
        {
            var strategy = dbContext.Database.CreateExecutionStrategy();
            await strategy.ExecuteAsync(async () =>
            {
                dbContext.ChangeTracker.Clear();
                await using var transaction = await dbContext.Database.BeginTransactionAsync(
                    IsolationLevel.ReadCommitted,
                    cancellationToken);
                if (!await dbContext.LockAssetAsync(ownerUserId, assetId, cancellationToken))
                {
                    outcome = "not_found";
                    throw AssetProblems.NotFound();
                }

                var now = timeProvider.GetUtcNow();
                // An edit past its expiry no longer blocks, whether or not it is marked yet.
                if (await dbContext.AssetEdits.AnyAsync(
                        edit => edit.AssetId == assetId
                            && edit.State == AssetEditState.Active
                            && edit.ExpiresAtUtc > now,
                        cancellationToken))
                {
                    outcome = "EditActive";
                    throw AssetProblems.DeleteBlocked();
                }

                // Read for the audit text only; one statement then deletes, however long the history.
                var asset = await dbContext.Assets
                    .AsNoTracking()
                    .Include(item => item.Valuations)
                    .SingleAsync(item => item.Id == assetId, cancellationToken);
                dbContext.Audits.Add(new Audit(
                    ownerUserId,
                    now,
                    "AssetDelete",
                    AssetAuditText.Deleted(asset.Id, DetailsOf(asset), AuditValuations(asset.Valuations))));
                // Valuations and edits go with the asset through the database cascade.
                await dbContext.Assets
                    .Where(item => item.Id == assetId)
                    .ExecuteDeleteAsync(cancellationToken);
                await dbContext.SaveChangesAsync(cancellationToken);
                await transaction.CommitAsync(cancellationToken);
            });

            outcome = "success";
            logger.LogInformation("Asset {AssetId} was deleted.", assetId);
        }
        catch (ApiProblemException exception)
        {
            logger.LogInformation(
                "Asset {AssetId} delete was rejected with status {StatusCode}.",
                assetId,
                exception.StatusCode);
            throw;
        }
        finally
        {
            AssetMetrics.RecordDelete(outcome, started);
        }
    }

    // Adds the duplicate-name error unless the name already has one. A missing name has one.
    private async Task CheckNameAsync(
        string ownerUserId,
        string? name,
        Guid? excludingId,
        Dictionary<string, string> errors,
        CancellationToken cancellationToken)
    {
        if (errors.ContainsKey("name") || string.IsNullOrWhiteSpace(name))
        {
            return;
        }

        var key = NameKey.For(name.Trim());
        if (await dbContext.Assets.AnyAsync(
                asset => asset.OwnerUserId == ownerUserId
                    && asset.NameKey == key
                    && (excludingId == null || asset.Id != excludingId),
                cancellationToken))
        {
            errors["name"] = AssetValidator.DuplicateNameMessage;
        }
    }

    // One query for every submitted account, whichever list and position it is in.
    private async Task CheckAccountsAsync(
        string ownerUserId,
        ValidCashFlowRules? rules,
        Dictionary<string, string> errors,
        CancellationToken cancellationToken)
    {
        if (rules is null)
        {
            return;
        }

        var incomeIds = rules.IncomeAccounts.Select(entry => entry.AccountId).ToList();
        var expenseIds = rules.ExpenseAccounts.Select(entry => entry.AccountId).ToList();
        var submitted = incomeIds.Concat(expenseIds).Distinct().ToList();
        if (submitted.Count == 0)
        {
            return;
        }

        var owned = await accountService.GetOwnedIdsAsync(ownerUserId, submitted, cancellationToken);
        AddUnowned("incomeAccounts", incomeIds, owned, errors);
        AddUnowned("expenseAccounts", expenseIds, owned, errors);
    }

    private static void AddUnowned(
        string list,
        IReadOnlyList<Guid> accountIds,
        IReadOnlySet<Guid> owned,
        Dictionary<string, string> errors)
    {
        for (var index = 0; index < accountIds.Count; index++)
        {
            if (!owned.Contains(accountIds[index]))
            {
                errors[$"{list}[{index}].accountId"] = AssetValidator.AccountMessage;
            }
        }
    }

    // A foreign key found a linked account missing (SQL error 547).
    private static bool IsDeletedAccount(DbUpdateException exception) =>
        exception.InnerException is SqlException { Number: 547 } sql
        && (sql.Message.Contains(IncomeAccountKeyName, StringComparison.Ordinal)
            || sql.Message.Contains(ExpenseAccountKeyName, StringComparison.Ordinal));

    private static bool IsNameViolation(DbUpdateException exception) =>
        exception.InnerException is SqlException { Number: 2601 or 2627 } sql
        && sql.Message.Contains(NameIndexName, StringComparison.Ordinal);

    private static ApiProblemException DuplicateName() =>
        AssetProblems.Invalid(new Dictionary<string, string> { ["name"] = AssetValidator.DuplicateNameMessage });

    // Active -> Saved, releasing the lease. Writes nothing unless it returns "success".
    private async Task<string> ClaimEditAsync(
        Guid assetId,
        Guid editId,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var edit = await dbContext.AssetEdits
            .AsNoTracking()
            .SingleOrDefaultAsync(item => item.Id == editId && item.AssetId == assetId, cancellationToken);
        if (edit is null)
        {
            return "changed";
        }

        if (edit.State == AssetEditState.Ended)
        {
            return "ended";
        }

        if (edit.IsExpiredAt(now))
        {
            return "expired";
        }

        return edit.TrySave(now)
            && await dbContext.TryMovePointerAsync(assetId, editId, null, cancellationToken)
            && await dbContext.TryPersistTransitionAsync(edit, cancellationToken)
                ? "success"
                : "changed";
    }

    private static AssetAuditDetails DetailsOf(Asset asset) =>
        new(
            asset.Name,
            asset.Description,
            asset.CurrencyCode,
            asset.OrderedIncomeAccounts()
                .Select(entry => new AssetAuditAccount(entry.AccountId, entry.OrderedDescriptions()))
                .ToList(),
            asset.OrderedExpenseAccounts()
                .Select(entry => new AssetAuditAccount(entry.AccountId, entry.OrderedDescriptions()))
                .ToList());

    private static List<AssetAuditValuation> AuditValuations(IEnumerable<AssetValuation> valuations) =>
        valuations
            .OrderByDescending(valuation => valuation.ValuationDate)
            .Select(valuation => new AssetAuditValuation(valuation.Value, valuation.ValuationDate))
            .ToList();

    private static string FormatTotal(decimal total, string currencyCode)
    {
        // The check constraint keeps every stored code supported.
        var minorUnits = Currency.TryGet(currencyCode, out var currency) ? currency!.MinorUnits : 2;
        return total.ToString($"F{minorUnits}", CultureInfo.InvariantCulture);
    }
}

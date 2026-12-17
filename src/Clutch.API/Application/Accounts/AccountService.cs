using System.Data;
using Clutch.API.Api.ProblemDetails;
using Clutch.API.Application.Categorisation;
using Clutch.API.Domain.Accounts;
using Clutch.API.Domain.Assets;
using Clutch.API.Domain.Audit;
using Clutch.API.Domain.Imports;
using Clutch.API.Domain.Shared;
using Clutch.API.Domain.Transactions;
using Clutch.API.Infrastructure.Categorisation;
using Clutch.API.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Clutch.API.Application.Accounts;

// Delete logs carry ids, status codes and exception types only: descriptions are user data.
public sealed class AccountService(
    AppDbContext dbContext,
    TimeProvider timeProvider,
    CategorisationWork work,
    CategorisationSignal signal,
    ILogger<AccountService> logger)
{
    public async Task<IReadOnlyList<Account>> GetOwnedAccountsAsync(
        string ownerUserId,
        CancellationToken cancellationToken) =>
        await OwnedAccounts(ownerUserId)
            .AsNoTracking()
            .OrderBy(account => account.Description)
            .ToListAsync(cancellationToken);

    public async Task<Account> CreateAsync(
        string ownerUserId,
        string? description,
        CancellationToken cancellationToken)
    {
        var validationErrors = new Dictionary<string, string[]>();
        var descriptionError = AccountDescriptionValidator.Validate(description);
        if (descriptionError != AccountDescriptionError.None)
        {
            validationErrors.Add("description", [DescriptionMessage(descriptionError)]);
        }

        if (validationErrors.Count > 0)
        {
            throw InvalidAccountDetails(validationErrors);
        }

        if (!Account.TryCreate(ownerUserId, description, out var account)
            || account is null)
        {
            throw InvalidAccountDetails(validationErrors);
        }

        dbContext.Accounts.Add(account);
        await dbContext.SaveChangesAsync(cancellationToken);
        return account;
    }

    public Task<Account?> GetOwnedAsync(
        string ownerUserId,
        Guid accountId,
        CancellationToken cancellationToken) =>
        OwnedAccounts(ownerUserId)
            .AsNoTracking()
            .SingleOrDefaultAsync(account => account.Id == accountId, cancellationToken);

    // Which of these accounts the caller owns, in one query.
    public async Task<IReadOnlySet<Guid>> GetOwnedIdsAsync(
        string ownerUserId,
        IReadOnlyCollection<Guid> accountIds,
        CancellationToken cancellationToken) =>
        (await OwnedAccounts(ownerUserId)
            .Where(account => accountIds.Contains(account.Id))
            .Select(account => account.Id)
            .ToListAsync(cancellationToken))
        .ToHashSet();

    public async Task<Account> UpdateDescriptionAsync(
        string ownerUserId,
        Guid accountId,
        string? description,
        CancellationToken cancellationToken)
    {
        var account = await OwnedAccounts(ownerUserId)
            .SingleOrDefaultAsync(account => account.Id == accountId, cancellationToken);
        if (account is null)
        {
            throw AccountNotFound();
        }

        if (!account.TryUpdateDescription(description))
        {
            throw InvalidAccountDescription(AccountDescriptionValidator.Validate(description));
        }

        await dbContext.SaveChangesAsync(cancellationToken);
        return account;
    }

    // specs/044-delete-account/data-model.md: the step order is also the lock order.
    public async Task DeleteAsync(
        string ownerUserId,
        Guid accountId,
        CancellationToken cancellationToken)
    {
        var started = AccountMetrics.Start();
        var outcome = "failure";
        try
        {
            await work.EnsureStateAsync(ownerUserId, cancellationToken);
            var hadSignals = false;
            var removedNames = false;
            var strategy = dbContext.Database.CreateExecutionStrategy();
            await strategy.ExecuteAsync(async () =>
            {
                outcome = "failure";
                dbContext.ChangeTracker.Clear();
                await using var transaction = await dbContext.Database.BeginTransactionAsync(
                    IsolationLevel.ReadCommitted,
                    cancellationToken);

                // A no-op update holds an exclusive row lock until the transaction ends.
                var owned = OwnedAccounts(ownerUserId).Where(account => account.Id == accountId);
                var locked = await owned.ExecuteUpdateAsync(
                    setters => setters.SetProperty(
                        account => account.ActiveImportId,
                        account => account.ActiveImportId),
                    cancellationToken);
                if (locked != 1)
                {
                    outcome = "not_found";
                    throw AccountNotFound();
                }

                // An import claim updates only its review row, so those rows are locked too
                // before they are checked.
                var reviews = dbContext.ImportReviews.Where(review => review.AccountId == accountId);
                await reviews.ExecuteUpdateAsync(
                    setters => setters.SetProperty(review => review.State, review => review.State),
                    cancellationToken);
                if (await reviews.AnyAsync(
                        review => review.State == ImportReviewState.Processing,
                        cancellationToken))
                {
                    outcome = "import_processing";
                    throw ImportBeingProcessed();
                }

                // Read for the audit text only.
                var details = await owned
                    .AsNoTracking()
                    .Select(account => new
                    {
                        account.Description,
                        Transactions = dbContext.Transactions.Count(item => item.AccountId == accountId),
                        Balances = dbContext.AccountAvailableBalances.Count(item => item.AccountId == accountId),
                        Reviews = dbContext.ImportReviews.Count(item => item.AccountId == accountId),
                    })
                    .SingleAsync(cancellationToken);
                var mortgageDetails = await owned
                    .Select(account => account.MortgageOpeningBalance != null)
                    .SingleAsync(cancellationToken)
                    ? "removed"
                    : "none";

                // Read for the audit text only. Union leaves each asset once.
                var assetIds = await dbContext.Set<AssetIncomeAccount>()
                    .Where(entry => entry.AccountId == accountId)
                    .Select(entry => entry.AssetId)
                    .Union(dbContext.Set<AssetExpenseAccount>()
                        .Where(entry => entry.AccountId == accountId)
                        .Select(entry => entry.AssetId))
                    .ToListAsync(cancellationToken);
                var unlinkedAssets = assetIds.Count == 0 ? "none" : string.Join(", ", assetIds.Order());

                hadSignals = await dbContext.Transactions.AnyAsync(
                    item => item.AccountId == accountId
                        && item.AllocationSource == AllocationSource.Manual
                        && item.CategoryNodeId != null,
                    cancellationToken);
                if (hadSignals)
                {
                    work.AddAll(ownerUserId);
                }

                // Read before the rows go: without signals, their names may still join other rows.
                var names = hadSignals
                    ? []
                    : await dbContext.Transactions
                        .Where(item => item.AccountId == accountId && item.MerchantKey != null)
                        .GroupBy(item => item.MerchantKey)
                        .Select(group => new
                        {
                            MerchantKey = group.Key,
                            DescriptionKey = group.Min(item => item.DescriptionKey),
                        })
                        .ToListAsync(cancellationToken);

                // Review rows go with their review through the database cascade.
                await reviews.ExecuteDeleteAsync(cancellationToken);
                await dbContext.Transactions
                    .Where(item => item.AccountId == accountId)
                    .ExecuteDeleteAsync(cancellationToken);
                await dbContext.AccountAvailableBalances
                    .Where(item => item.AccountId == accountId)
                    .ExecuteDeleteAsync(cancellationToken);
                // The mortgage details are columns of the account and its rate changes cascade with it.
                // Asset links, and each link's descriptions, go with the account through the
                // database cascade (specs/056-asset-multiple-accounts/research.md R1).
                dbContext.Audits.Add(new Audit(
                    ownerUserId,
                    timeProvider.GetUtcNow(),
                    "AccountDelete",
                    $"Account {accountId} ({details.Description}) was deleted with "
                    + $"{details.Transactions} transactions, {details.Balances} available balances "
                    + $"and {details.Reviews} import reviews. Mortgage details: {mortgageDetails}."
                    + $" Assets unlinked: {unlinkedAssets}."));
                await owned.ExecuteDeleteAsync(cancellationToken);
                await dbContext.SaveChangesAsync(cancellationToken);
                removedNames = await work.AddNameChangesAsync(
                    ownerUserId,
                    names.Select(name => (name.MerchantKey, name.DescriptionKey)),
                    removed: true,
                    cancellationToken);
                if (removedNames)
                {
                    await dbContext.SaveChangesAsync(cancellationToken);
                    await work.RequestScoringAsync(ownerUserId, cancellationToken);
                }

                if (hadSignals)
                {
                    await work.RecordSignalChangeAsync(ownerUserId, manualAction: false, cancellationToken);
                }

                await transaction.CommitAsync(cancellationToken);
            });
            if (hadSignals || removedNames)
            {
                signal.Raise(ownerUserId, "delete");
            }

            outcome = "success";
            logger.LogInformation("Account {AccountId} was deleted.", accountId);
        }
        catch (ApiProblemException exception)
        {
            logger.LogInformation(
                "Delete of account {AccountId} was rejected with status {StatusCode}.",
                accountId,
                exception.StatusCode);
            throw;
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogError(
                "Account {AccountId} could not be deleted: {ExceptionType}.",
                accountId,
                exception.GetType().Name);
            throw;
        }
        finally
        {
            AccountMetrics.RecordDelete(outcome, started);
        }
    }

    private IQueryable<Account> OwnedAccounts(string ownerUserId) =>
        dbContext.Accounts.Where(account => account.OwnerUserId == ownerUserId);

    private static ApiProblemException InvalidAccountDetails(
        IReadOnlyDictionary<string, string[]> errors) =>
        new(
            StatusCodes.Status400BadRequest,
            "The account details are invalid.",
            "Provide a description without financial identifiers.",
            errors);

    private static ApiProblemException InvalidAccountDescription(AccountDescriptionError error) =>
        new(
            StatusCodes.Status400BadRequest,
            "The account description is invalid.",
            "Enter a non-empty description without sensitive identifiers.",
            new Dictionary<string, string[]>
            {
                ["description"] = [DescriptionMessage(error)],
            });

    // The submitted text is never repeated: it may hold the identifier being refused.
    private static string DescriptionMessage(AccountDescriptionError error) =>
        error switch
        {
            AccountDescriptionError.Blank => "Enter an account description.",
            AccountDescriptionError.TooLong => "Enter a description of up to 200 characters.",
            AccountDescriptionError.ContainsIdentifier =>
                "Remove account and card numbers from the description.",
            _ => throw new ArgumentOutOfRangeException(nameof(error)),
        };

    private static ApiProblemException AccountNotFound() =>
        new(
            StatusCodes.Status404NotFound,
            "Account not found.",
            "The account does not exist or is not available to this user.");

    private static ApiProblemException ImportBeingProcessed() =>
        new(
            StatusCodes.Status409Conflict,
            "The account cannot be deleted.",
            "An import into this account is being processed. Try again when it has finished.");
}

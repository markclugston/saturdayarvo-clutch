using System.Data;
using Clutch.API.Api.ProblemDetails;
using Clutch.API.Domain.Accounts;
using Clutch.API.Domain.Assets;
using Clutch.API.Domain.Audit;
using Clutch.API.Domain.Imports;
using Clutch.API.Domain.Shared;
using Clutch.API.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Clutch.API.Application.Accounts;

// Delete logs carry ids, status codes and exception types only: descriptions are user data.
public sealed class AccountService(
    AppDbContext dbContext,
    TimeProvider timeProvider,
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
        string? currencyCode,
        CancellationToken cancellationToken)
    {
        var validationErrors = new Dictionary<string, string[]>();
        var descriptionError = AccountDescriptionValidator.Validate(description);
        if (descriptionError != AccountDescriptionError.None)
        {
            validationErrors.Add("description", [DescriptionMessage(descriptionError)]);
        }

        if (!Currency.TryGet(currencyCode, out _))
        {
            validationErrors.Add("currencyCode", ["Select a supported currency."]);
        }

        if (validationErrors.Count > 0)
        {
            throw InvalidAccountDetails(validationErrors);
        }

        if (!Account.TryCreate(ownerUserId, description, currencyCode, out var account)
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
                        account.CurrencyCode,
                        Transactions = dbContext.Transactions.Count(item => item.AccountId == accountId),
                        Balances = dbContext.AccountAvailableBalances.Count(item => item.AccountId == accountId),
                        Reviews = dbContext.ImportReviews.Count(item => item.AccountId == accountId),
                    })
                    .SingleAsync(cancellationToken);
                var linked = dbContext.Mortgages.Where(mortgage => mortgage.AccountId == accountId);
                var mortgageIds = await linked.Select(mortgage => mortgage.Id).ToListAsync(cancellationToken);
                var unlinked = mortgageIds.Count == 0 ? "none" : string.Join(", ", mortgageIds.Order());

                // Read for the audit text only. Union leaves each asset once.
                var assetIds = await dbContext.Set<AssetIncomeAccount>()
                    .Where(entry => entry.AccountId == accountId)
                    .Select(entry => entry.AssetId)
                    .Union(dbContext.Set<AssetExpenseAccount>()
                        .Where(entry => entry.AccountId == accountId)
                        .Select(entry => entry.AssetId))
                    .ToListAsync(cancellationToken);
                var unlinkedAssets = assetIds.Count == 0 ? "none" : string.Join(", ", assetIds.Order());

                // Review rows go with their review through the database cascade.
                await reviews.ExecuteDeleteAsync(cancellationToken);
                await dbContext.Transactions
                    .Where(item => item.AccountId == accountId)
                    .ExecuteDeleteAsync(cancellationToken);
                await dbContext.AccountAvailableBalances
                    .Where(item => item.AccountId == accountId)
                    .ExecuteDeleteAsync(cancellationToken);
                // The version moves so an open edit of the mortgage gets the version conflict.
                await linked.ExecuteUpdateAsync(
                    setters => setters
                        .SetProperty(mortgage => mortgage.AccountId, (Guid?)null)
                        .SetProperty(mortgage => mortgage.Version, mortgage => mortgage.Version + 1),
                    cancellationToken);

                // Asset links, and an income link's descriptions, go with the account through the
                // database cascade (specs/056-asset-multiple-accounts/research.md R1).
                dbContext.Audits.Add(new Audit(
                    ownerUserId,
                    timeProvider.GetUtcNow(),
                    "AccountDelete",
                    $"Account {accountId} ({details.Description}, {details.CurrencyCode}) was deleted with "
                    + $"{details.Transactions} transactions, {details.Balances} available balances "
                    + $"and {details.Reviews} import reviews. Mortgages unlinked: {unlinked}."
                    + $" Assets unlinked: {unlinkedAssets}."));
                await owned.ExecuteDeleteAsync(cancellationToken);
                await dbContext.SaveChangesAsync(cancellationToken);
                await transaction.CommitAsync(cancellationToken);
            });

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

    public static IReadOnlyList<Currency> GetCurrencies() => Currency.All;

    private IQueryable<Account> OwnedAccounts(string ownerUserId) =>
        dbContext.Accounts.Where(account => account.OwnerUserId == ownerUserId);

    private static ApiProblemException InvalidAccountDetails(
        IReadOnlyDictionary<string, string[]> errors) =>
        new(
            StatusCodes.Status400BadRequest,
            "The account details are invalid.",
            "Provide a supported currency and a description without financial identifiers.",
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

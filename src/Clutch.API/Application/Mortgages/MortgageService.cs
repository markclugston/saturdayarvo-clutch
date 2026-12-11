using System.Data;
using Clutch.API.Api.ProblemDetails;
using Clutch.API.Domain.Audit;
using Clutch.API.Domain.Mortgages;
using Clutch.API.Infrastructure.Persistence;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace Clutch.API.Application.Mortgages;

/// <summary>An account's mortgage details; the four detail values are null together when it has none.</summary>
public sealed record AccountMortgage(
    Guid AccountId,
    string AccountName,
    decimal? OpeningBalance,
    int? Duration,
    DateOnly? DisbursalDate,
    PaymentFrequency? PaymentFrequency,
    IReadOnlyList<RateChangeValue> InterestRateChanges,
    int Version);

public sealed class MortgageService(
    AppDbContext dbContext,
    TimeProvider timeProvider,
    ILogger<MortgageService> logger)
{
    public const string ChangedProblemType = "/problems/mortgage-changed";

    /// <summary>The user's accounts with complete mortgage details, by description then id.</summary>
    public async Task<IReadOnlyList<AccountMortgage>> ListAsync(
        string ownerUserId,
        CancellationToken cancellationToken)
    {
        var accounts = await dbContext.Accounts
            .AsNoTracking()
            .Where(account => account.OwnerUserId == ownerUserId
                && account.MortgageOpeningBalance != null
                && account.MortgageDisbursalDate != null
                && account.MortgageDuration != null
                && account.MortgagePaymentFrequency != null
                && dbContext.MortgageInterestRateChanges.Any(change => change.AccountId == account.Id))
            .OrderBy(account => account.Description)
            .ThenBy(account => account.Id)
            .Select(account => new
            {
                account.Id,
                account.Description,
                account.MortgageOpeningBalance,
                account.MortgageDuration,
                account.MortgageDisbursalDate,
                account.MortgagePaymentFrequency,
                account.MortgageVersion,
            })
            .ToListAsync(cancellationToken);
        if (accounts.Count == 0)
        {
            return [];
        }

        var ids = accounts.Select(account => account.Id).ToList();
        var changes = (await dbContext.MortgageInterestRateChanges
                .AsNoTracking()
                .Where(change => ids.Contains(change.AccountId))
                .OrderBy(change => change.EffectiveDate)
                .Select(change => new { change.AccountId, change.NewInterestRate, change.EffectiveDate })
                .ToListAsync(cancellationToken))
            .ToLookup(change => change.AccountId);

        return accounts
            .Select(account => new AccountMortgage(
                account.Id,
                account.Description,
                account.MortgageOpeningBalance,
                account.MortgageDuration,
                account.MortgageDisbursalDate,
                account.MortgagePaymentFrequency,
                changes[account.Id]
                    .Select(change => new RateChangeValue(change.NewInterestRate, change.EffectiveDate))
                    .ToList(),
                account.MortgageVersion))
            .ToList();
    }

    /// <summary>The account's mortgage details, or 404 for an account that is not the user's.</summary>
    public async Task<AccountMortgage> GetAsync(
        string ownerUserId,
        Guid accountId,
        CancellationToken cancellationToken)
    {
        var account = await dbContext.Accounts
            .AsNoTracking()
            .Where(item => item.Id == accountId && item.OwnerUserId == ownerUserId)
            .Select(item => new
            {
                item.Description,
                item.MortgageOpeningBalance,
                item.MortgageDuration,
                item.MortgageDisbursalDate,
                item.MortgagePaymentFrequency,
                item.MortgageVersion,
            })
            .SingleOrDefaultAsync(cancellationToken)
            ?? throw NotFound();
        var changes = await RateChangesAsync(accountId, cancellationToken);
        return new AccountMortgage(
            accountId,
            account.Description,
            account.MortgageOpeningBalance,
            account.MortgageDuration,
            account.MortgageDisbursalDate,
            account.MortgagePaymentFrequency,
            changes,
            account.MortgageVersion);
    }

    public async Task<AccountMortgage> SaveAsync(
        string ownerUserId,
        Guid accountId,
        int version,
        MortgageCandidate candidate,
        CancellationToken cancellationToken)
    {
        var started = MortgageMetrics.Start();
        var operation = "update";
        var outcome = "failure";
        try
        {
            var strategy = dbContext.Database.CreateExecutionStrategy();
            await strategy.ExecuteAsync(async () =>
            {
                dbContext.ChangeTracker.Clear();
                var account = await dbContext.Accounts
                    .AsNoTracking()
                    .Where(item => item.Id == accountId && item.OwnerUserId == ownerUserId)
                    .Select(item => new { item.Description, item.MortgageVersion, item.MortgageOpeningBalance })
                    .SingleOrDefaultAsync(cancellationToken);
                if (account is null)
                {
                    outcome = "not_found";
                    throw NotFound();
                }

                operation = account.MortgageOpeningBalance is null ? "create" : "update";
                if (account.MortgageVersion != version)
                {
                    outcome = "conflict";
                    throw Changed();
                }

                var result = MortgageValidator.Validate(candidate, timeProvider);
                if (result.Value is not { } valid)
                {
                    outcome = "invalid";
                    throw Invalid(result.Errors);
                }

                await using var transaction = await dbContext.Database.BeginTransactionAsync(
                    IsolationLevel.ReadCommitted,
                    cancellationToken);
                var updated = await dbContext.Accounts
                    .Where(item => item.Id == accountId
                        && item.OwnerUserId == ownerUserId
                        && item.MortgageVersion == version)
                    .ExecuteUpdateAsync(
                        setters => setters
                            .SetProperty(item => item.MortgageOpeningBalance, (decimal?)valid.OpeningBalance)
                            .SetProperty(item => item.MortgageDisbursalDate, (DateOnly?)valid.DisbursalDate)
                            .SetProperty(item => item.MortgageDuration, (int?)valid.Duration)
                            .SetProperty(item => item.MortgagePaymentFrequency, (PaymentFrequency?)valid.PaymentFrequency)
                            .SetProperty(item => item.MortgageVersion, version + 1),
                        cancellationToken);
                if (updated != 1)
                {
                    outcome = "conflict";
                    throw await ChangedOrGoneAsync(ownerUserId, accountId, cancellationToken);
                }

                await ReplaceRateChangesAsync(accountId, valid.RateChanges, cancellationToken);
                dbContext.Audits.Add(new Audit(
                    ownerUserId,
                    timeProvider.GetUtcNow(),
                    operation == "create" ? "MortgageCreate" : "MortgageUpdate",
                    $"Mortgage details of account {account.Description} were "
                    + (operation == "create" ? "created." : "updated.")));
                try
                {
                    await dbContext.SaveChangesAsync(cancellationToken);
                }
                catch (DbUpdateException exception) when (IsUniqueViolation(exception))
                {
                    // Two saves replaced the same rate-change dates at once: the other one won.
                    outcome = "conflict";
                    throw Changed();
                }

                await transaction.CommitAsync(cancellationToken);
            });

            outcome = "success";
            logger.LogInformation("Mortgage details of account {AccountId} were saved.", accountId);
            return await GetAsync(ownerUserId, accountId, cancellationToken);
        }
        catch (ApiProblemException exception)
        {
            logger.LogInformation(
                "A mortgage save for account {AccountId} was rejected with status {StatusCode}.",
                accountId,
                exception.StatusCode);
            throw;
        }
        finally
        {
            MortgageMetrics.RecordSave(operation, outcome, started);
        }
    }

    private async Task ReplaceRateChangesAsync(
        Guid accountId,
        IReadOnlyList<RateChangeValue> values,
        CancellationToken cancellationToken)
    {
        await dbContext.MortgageInterestRateChanges
            .Where(change => change.AccountId == accountId)
            .ExecuteDeleteAsync(cancellationToken);
        dbContext.MortgageInterestRateChanges.AddRange(InterestRateChange.ForAccount(accountId, values));
    }

    private async Task<List<RateChangeValue>> RateChangesAsync(
        Guid accountId,
        CancellationToken cancellationToken) =>
        (await dbContext.MortgageInterestRateChanges
            .AsNoTracking()
            .Where(change => change.AccountId == accountId)
            .OrderBy(change => change.EffectiveDate)
            .Select(change => new { change.NewInterestRate, change.EffectiveDate })
            .ToListAsync(cancellationToken))
        .Select(change => new RateChangeValue(change.NewInterestRate, change.EffectiveDate))
        .ToList();

    private async Task<ApiProblemException> ChangedOrGoneAsync(
        string ownerUserId,
        Guid accountId,
        CancellationToken cancellationToken) =>
        await dbContext.Accounts.AsNoTracking().AnyAsync(
            account => account.Id == accountId && account.OwnerUserId == ownerUserId,
            cancellationToken)
            ? Changed()
            : NotFound();

    private static bool IsUniqueViolation(DbUpdateException exception) =>
        exception.InnerException is SqlException { Number: 2601 or 2627 };

    private static ApiProblemException Invalid(IReadOnlyDictionary<string, string> errors) =>
        new(
            StatusCodes.Status400BadRequest,
            "The mortgage is invalid.",
            "Correct the highlighted fields and try again.",
            errors.ToDictionary(pair => pair.Key, pair => new[] { pair.Value }));

    private static ApiProblemException NotFound() =>
        new(
            StatusCodes.Status404NotFound,
            "Account not found.",
            "The account does not exist or is not available to this user.");

    private static ApiProblemException Changed() =>
        new(
            StatusCodes.Status409Conflict,
            "The mortgage changed.",
            "This mortgage was changed elsewhere; reload to see the latest",
            type: ChangedProblemType);
}

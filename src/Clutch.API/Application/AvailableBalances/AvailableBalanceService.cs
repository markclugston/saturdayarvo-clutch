using Clutch.API.Api.ProblemDetails;
using Clutch.API.Domain.Accounts;
using Clutch.API.Domain.Audit;
using Clutch.API.Domain.Shared;
using Clutch.API.Infrastructure.Persistence;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace Clutch.API.Application.AvailableBalances;

// Logs carry ids, status codes and exception types only: amounts are financial data.
public sealed class AvailableBalanceService(
    AppDbContext dbContext,
    TimeProvider timeProvider,
    ILogger<AvailableBalanceService> logger)
{
    public async Task<IReadOnlyList<AvailableBalanceItem>> ListAsync(
        string ownerUserId,
        Guid accountId,
        CancellationToken cancellationToken)
    {
        // One query: the owned account with its entries, read newest first from the unique index.
        var account = await dbContext.Accounts
            .AsNoTracking()
            .Where(item => item.Id == accountId && item.OwnerUserId == ownerUserId)
            .Select(item => new
            {
                item.CurrencyCode,
                Balances = dbContext.AccountAvailableBalances
                    .Where(balance => balance.AccountId == item.Id)
                    .OrderByDescending(balance => balance.BalanceDate)
                    .Select(balance => new { balance.Id, balance.BalanceDate, balance.Amount })
                    .ToList(),
            })
            .SingleOrDefaultAsync(cancellationToken)
            ?? throw AvailableBalanceProblems.AccountNotFound();

        var currency = CurrencyOf(account.CurrencyCode);
        return account.Balances
            .Select(balance => AvailableBalanceItem.From(
                balance.Id,
                balance.BalanceDate,
                balance.Amount,
                currency))
            .ToList();
    }

    public async Task<AvailableBalanceItem> CreateAsync(
        string ownerUserId,
        Guid accountId,
        AvailableBalanceCandidate candidate,
        CancellationToken cancellationToken)
    {
        var started = AvailableBalanceMetrics.Start();
        var outcome = "failure";
        try
        {
            var account = await dbContext.Accounts
                .AsNoTracking()
                .Where(item => item.Id == accountId && item.OwnerUserId == ownerUserId)
                .Select(item => new { item.Description, item.CurrencyCode })
                .SingleOrDefaultAsync(cancellationToken);
            if (account is null)
            {
                outcome = "not_found";
                throw AvailableBalanceProblems.AccountNotFound();
            }

            var currency = CurrencyOf(account.CurrencyCode);
            var result = AvailableBalanceValidator.Validate(candidate, currency, timeProvider);
            var errors = new Dictionary<string, string>(result.Errors, StringComparer.Ordinal);
            if (result.BalanceDate is { } date
                && await dbContext.AccountAvailableBalances.AnyAsync(
                    balance => balance.AccountId == accountId && balance.BalanceDate == date,
                    cancellationToken))
            {
                errors["balanceDate"] = AvailableBalanceValidator.DuplicateDateMessage;
            }

            if (result.Value is not { } valid || errors.Count > 0)
            {
                outcome = "invalid";
                throw AvailableBalanceProblems.Invalid(errors);
            }

            var created = AvailableBalance.Create(accountId, valid);
            dbContext.AccountAvailableBalances.Add(created);
            dbContext.Audits.Add(new Audit(
                ownerUserId,
                timeProvider.GetUtcNow(),
                "AvailableBalanceCreate",
                $"{Describe(created.BalanceDate, created.Amount, currency)} was added to account {account.Description}."));
            try
            {
                // One SaveChanges is one transaction: the entry and its audit row together.
                await dbContext.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateException exception) when (IsUniqueViolation(exception))
            {
                // Another request saved this date after the check above.
                outcome = "invalid";
                throw AvailableBalanceProblems.Invalid(new Dictionary<string, string>
                {
                    ["balanceDate"] = AvailableBalanceValidator.DuplicateDateMessage,
                });
            }

            outcome = "success";
            logger.LogInformation(
                "Available balance {AvailableBalanceId} was added to account {AccountId}.",
                created.Id,
                accountId);
            return AvailableBalanceItem.From(created, currency);
        }
        catch (ApiProblemException exception)
        {
            logger.LogInformation(
                "An available balance for account {AccountId} was rejected with status {StatusCode}.",
                accountId,
                exception.StatusCode);
            throw;
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogError(
                "An available balance could not be saved to account {AccountId}: {ExceptionType}.",
                accountId,
                exception.GetType().Name);
            throw;
        }
        finally
        {
            AvailableBalanceMetrics.RecordCreate(outcome, started);
        }
    }

    public async Task DeleteAsync(
        string ownerUserId,
        Guid accountId,
        Guid availableBalanceId,
        CancellationToken cancellationToken)
    {
        var started = AvailableBalanceMetrics.Start();
        var outcome = "failure";
        try
        {
            var found = await (
                from balance in dbContext.AccountAvailableBalances
                join account in dbContext.Accounts on balance.AccountId equals account.Id
                where balance.Id == availableBalanceId
                    && balance.AccountId == accountId
                    && account.OwnerUserId == ownerUserId
                select new { Balance = balance, account.Description, account.CurrencyCode })
                .SingleOrDefaultAsync(cancellationToken);
            if (found is null)
            {
                outcome = "not_found";
                throw AvailableBalanceProblems.NotFound();
            }

            var deleted = found.Balance;
            var currency = CurrencyOf(found.CurrencyCode);
            dbContext.AccountAvailableBalances.Remove(deleted);
            dbContext.Audits.Add(new Audit(
                ownerUserId,
                timeProvider.GetUtcNow(),
                "AvailableBalanceDelete",
                $"{Describe(deleted.BalanceDate, deleted.Amount, currency)} was deleted from account {found.Description}."));
            try
            {
                await dbContext.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateConcurrencyException)
            {
                // Another request removed the row between the load and the save.
                outcome = "not_found";
                throw AvailableBalanceProblems.NotFound();
            }

            outcome = "success";
            logger.LogInformation(
                "Available balance {AvailableBalanceId} was deleted from account {AccountId}.",
                availableBalanceId,
                accountId);
        }
        catch (ApiProblemException exception)
        {
            logger.LogInformation(
                "Delete of available balance {AvailableBalanceId} from account {AccountId} was rejected with status {StatusCode}.",
                availableBalanceId,
                accountId,
                exception.StatusCode);
            throw;
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogError(
                "Available balance {AvailableBalanceId} could not be deleted from account {AccountId}: {ExceptionType}.",
                availableBalanceId,
                accountId,
                exception.GetType().Name);
            throw;
        }
        finally
        {
            AvailableBalanceMetrics.RecordDelete(outcome, started);
        }
    }

    // The accounts check constraint keeps every stored code supported.
    private static Currency CurrencyOf(string code) =>
        Currency.TryGet(code, out var currency)
            ? currency!
            : throw new InvalidOperationException("The account currency is not supported.");

    private static string Describe(DateOnly date, decimal amount, Currency currency) =>
        $"Available balance {AvailableBalanceText.Date(date)} {AvailableBalanceText.Amount(amount, currency)} {currency.Code}";

    private static bool IsUniqueViolation(DbUpdateException exception) =>
        exception.InnerException is SqlException { Number: 2601 or 2627 };
}

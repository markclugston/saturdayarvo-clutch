using System.Globalization;
using Clutch.API.Api.ProblemDetails;
using Clutch.API.Domain.Assets;
using Clutch.API.Domain.Dashboard;
using Clutch.API.Domain.Shared;
using Clutch.API.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Clutch.API.Application.Dashboard;

public sealed record PropertiesResponse(IReadOnlyList<AssetNetPositionItem> Assets);

public sealed record AssetNetPositionItem(
    string Name,
    string CurrencyCode,
    AssetLatestValuationItem? LatestValuation,
    IReadOnlyList<AssetNetPositionMonthItem> Months,
    string Debt);

public sealed record AssetLatestValuationItem(string Value, string ValuationDate);

public sealed record AssetNetPositionMonthItem(string Month, string Position, string Income, string Expense);

public static class PropertiesRequest
{
    public static DateOnly ParseAsOf(string? value, TimeProvider timeProvider) =>
        AsOfDate.Parse(value, timeProvider, "The properties request is invalid.");
}

// Logs carry counts and status codes only: amounts and descriptions are financial data.
public sealed class PropertiesService(
    AppDbContext dbContext,
    MonthEndData monthEndData,
    TimeProvider timeProvider,
    ILogger<PropertiesService> logger)
{
    public async Task<PropertiesResponse> GetAsync(
        string ownerUserId,
        string? asOf,
        CancellationToken cancellationToken)
    {
        var started = DashboardMetrics.Start();
        var outcome = "failure";
        try
        {
            var date = PropertiesRequest.ParseAsOf(asOf, timeProvider);
            var rows = await monthEndData.ReadAsync(ownerUserId, date, cancellationToken);
            var accounts = rows.Accounts
                .Select(account => new CashAccount(account.Id, account.CurrencyCode))
                .ToList();
            var ownedAssets = dbContext.Assets
                .AsNoTracking()
                .Where(asset => asset.OwnerUserId == ownerUserId);

            var assets = await ReadAssetNetPositionsAsync(
                ownedAssets, accounts, rows.Balances, date, cancellationToken);
            outcome = "success";
            logger.LogInformation(
                "Property figures were read with {AssetChartCount} asset charts.",
                assets.Count);
            return new PropertiesResponse(assets);
        }
        catch (ApiProblemException exception)
        {
            outcome = "invalid";
            logger.LogInformation(
                "A property figures read was rejected with status {StatusCode}.",
                exception.StatusCode);
            throw;
        }
        finally
        {
            DashboardMetrics.RecordPropertiesRead(outcome, started);
        }
    }

    // Only the owner's assets and accounts are read; a link to an account the owner does not hold is ignored.
    private async Task<List<AssetNetPositionItem>> ReadAssetNetPositionsAsync(
        IQueryable<Asset> ownedAssets,
        IReadOnlyList<CashAccount> ownedAccounts,
        IReadOnlyList<CashBalance> balances,
        DateOnly date,
        CancellationToken cancellationToken)
    {
        var currencies = ownedAccounts.ToDictionary(account => account.Id, account => account.CurrencyCode);
        var linked = await ownedAssets
            .Where(asset => asset.IncomeAccounts.Any() && asset.ExpenseAccounts.Any())
            .Select(asset => new
            {
                asset.Id,
                asset.Name,
                asset.CurrencyCode,
                Income = asset.IncomeAccounts
                    .Select(entry => new { entry.AccountId, Descriptions = entry.Descriptions.Select(item => item.Description) }),
                Expense = asset.ExpenseAccounts
                    .Select(entry => new { entry.AccountId, Descriptions = entry.Descriptions.Select(item => item.Description) }),
            })
            .ToListAsync(cancellationToken);

        NetPositionLinkedAccount[] Link(IEnumerable<(Guid AccountId, List<string> Descriptions)> entries) => entries
            .Where(entry => currencies.ContainsKey(entry.AccountId))
            .Select(entry => new NetPositionLinkedAccount(entry.AccountId, currencies[entry.AccountId], entry.Descriptions))
            .ToArray();

        var rules = linked
            .Select(asset => new NetPositionAssetRules(
                asset.Id,
                asset.Name,
                asset.CurrencyCode,
                Link(asset.Income.Select(entry => (entry.AccountId, entry.Descriptions.ToList()))),
                Link(asset.Expense.Select(entry => (entry.AccountId, entry.Descriptions.ToList())))))
            .ToList();
        if (rules.Count == 0)
        {
            return [];
        }

        var accountIds = rules
            .SelectMany(asset => asset.IncomeAccounts.Concat(asset.ExpenseAccounts))
            .Select(account => account.AccountId)
            .Distinct()
            .ToList();
        var assetIds = rules.Select(asset => asset.AssetId).ToList();
        var firstOfMonth = new DateOnly(date.Year, date.Month, 1);
        var transactions = await dbContext.Transactions
            .AsNoTracking()
            .Where(transaction => transaction.TransactionDate < firstOfMonth
                && accountIds.Contains(transaction.AccountId))
            .Select(transaction => new NetPositionTransaction(
                transaction.AccountId,
                transaction.TransactionDate,
                transaction.Description,
                transaction.Amount,
                transaction.Direction))
            .ToListAsync(cancellationToken);
        var valuations = await dbContext.AssetValuations
            .AsNoTracking()
            .Where(valuation => assetIds.Contains(valuation.AssetId))
            .Select(valuation => new NetPositionValuation(valuation.AssetId, valuation.ValuationDate, valuation.Value))
            .ToListAsync(cancellationToken);

        return AssetNetPosition.Calculate(rules, transactions, valuations, date, balances)
            .Select(ToItem)
            .ToList();
    }

    private static AssetNetPositionItem ToItem(AssetNetPositionCard card)
    {
        var amount = AmountFormatter(card.CurrencyCode);
        return new AssetNetPositionItem(
            card.Name,
            card.CurrencyCode,
            card.LatestValuation is { } valuation
                ? new AssetLatestValuationItem(
                    amount(valuation.Value),
                    valuation.Date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture))
                : null,
            card.Months
                .Select(month => new AssetNetPositionMonthItem(
                    month.Month.ToString("yyyy-MM", CultureInfo.InvariantCulture),
                    amount(month.Position),
                    amount(month.Income),
                    amount(month.Expense)))
                .ToList(),
            amount(card.Debt));
    }

    // Amounts are written to the currency's minor units.
    private static Func<decimal, string> AmountFormatter(string currencyCode)
    {
        var minorUnits = Currency.TryGet(currencyCode, out var currency) ? currency!.MinorUnits : 2;
        var format = "F" + minorUnits.ToString(CultureInfo.InvariantCulture);
        return value => value.ToString(format, CultureInfo.InvariantCulture);
    }
}

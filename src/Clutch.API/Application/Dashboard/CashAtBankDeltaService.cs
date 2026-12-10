using System.Globalization;
using Clutch.API.Api.Endpoints;
using Clutch.API.Api.ProblemDetails;
using Clutch.API.Domain.Assets;
using Clutch.API.Domain.Dashboard;
using Clutch.API.Domain.Shared;
using Clutch.API.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Clutch.API.Application.Dashboard;

public sealed record CashDeltaResponse(
    IReadOnlyList<CashDeltaChartItem> Charts,
    IReadOnlyList<NetPositionItem> NetPositions,
    IReadOnlyList<AssetNetPositionItem> AssetNetPositions);

public sealed record AssetNetPositionItem(
    string Name,
    string CurrencyCode,
    AssetLatestValuationItem? LatestValuation,
    IReadOnlyList<AssetNetPositionMonthItem> Months,
    string Debt);

public sealed record AssetLatestValuationItem(string Value, string ValuationDate);

public sealed record AssetNetPositionMonthItem(string Month, string Position, string Income, string Expense);

public sealed record NetPositionItem(string CurrencyCode, NetPositionMonthItem Latest, NetPositionMonthItem? Prior);

public sealed record NetPositionMonthItem(
    string Month,
    string TotalAssets,
    string TotalLiabilities,
    string NetPosition);

public sealed record CashDeltaChartItem(string CurrencyCode, IReadOnlyList<CashDeltaMonthItem> Months);

public sealed record CashDeltaMonthItem(string Month, string Total, string Delta);

public static class CashAtBankDeltaRequest
{
    public static DateOnly ParseAsOf(string? value, TimeProvider timeProvider) =>
        AsOfDate.Parse(value, timeProvider, "The cash at bank request is invalid.");
}

// Logs carry counts and status codes only: amounts and descriptions are financial data.
public sealed class CashAtBankDeltaService(
    AppDbContext dbContext,
    MonthEndData monthEndData,
    TimeProvider timeProvider,
    ILogger<CashAtBankDeltaService> logger)
{
    public async Task<CashDeltaResponse> GetAsync(
        string ownerUserId,
        string? asOf,
        CancellationToken cancellationToken)
    {
        var started = DashboardMetrics.Start();
        var outcome = "failure";
        try
        {
            var date = CashAtBankDeltaRequest.ParseAsOf(asOf, timeProvider);
            var rows = await monthEndData.ReadAsync(ownerUserId, date, cancellationToken);
            var accounts = rows.Accounts
                .Select(account => new CashAccount(account.Id, account.CurrencyCode))
                .ToList();
            var balances = rows.Balances;
            var available = rows.Available;
            var assets = rows.Assets
                .Select(asset => new NetPositionAsset(asset.Id, asset.CurrencyCode))
                .ToList();
            var valuations = rows.Valuations;
            var ownedAssets = dbContext.Assets
                .AsNoTracking()
                .Where(asset => asset.OwnerUserId == ownerUserId);

            var charts = CashAtBankDelta.Calculate(accounts, balances, available, date)
                .Select(ToItem)
                .ToList();
            var netPositions = NetPosition.Calculate(accounts, balances, available, assets, valuations, date)
                .Select(ToItem)
                .ToList();
            var assetNetPositions = await ReadAssetNetPositionsAsync(
                ownedAssets, accounts, balances, date, cancellationToken);
            outcome = "success";
            logger.LogInformation(
                "Cash at bank deltas were read with {ChartCount} charts, {NetPositionCount} net positions and {AssetChartCount} asset charts.",
                charts.Count,
                netPositions.Count,
                assetNetPositions.Count);
            return new CashDeltaResponse(charts, netPositions, assetNetPositions);
        }
        catch (ApiProblemException exception)
        {
            outcome = "invalid";
            logger.LogInformation(
                "A cash at bank delta read was rejected with status {StatusCode}.",
                exception.StatusCode);
            throw;
        }
        finally
        {
            DashboardMetrics.RecordCashDeltaRead(outcome, started);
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
                    MonthText(month.Month),
                    amount(month.Position),
                    amount(month.Income),
                    amount(month.Expense)))
                .ToList(),
            amount(card.Debt));
    }

    private static CashDeltaChartItem ToItem(CashDeltaChart chart)
    {
        var amount = AmountFormatter(chart.CurrencyCode);
        return new CashDeltaChartItem(
            chart.CurrencyCode,
            chart.Months
                .Select(month => new CashDeltaMonthItem(
                    MonthText(month.Month),
                    amount(month.Total),
                    amount(month.Delta)))
                .ToList());
    }

    private static NetPositionItem ToItem(NetPositionCard card)
    {
        var amount = AmountFormatter(card.CurrencyCode);
        NetPositionMonthItem Month(MonthEndNetPosition position) => new(
            MonthText(position.Month),
            amount(position.TotalAssets),
            amount(position.TotalLiabilities),
            amount(position.Net));
        return new NetPositionItem(
            card.CurrencyCode,
            Month(card.Latest),
            card.Prior is null ? null : Month(card.Prior));
    }

    private static string MonthText(DateOnly month) => month.ToString("yyyy-MM", CultureInfo.InvariantCulture);

    // Amounts are written to the currency's minor units.
    private static Func<decimal, string> AmountFormatter(string currencyCode)
    {
        var minorUnits = Currency.TryGet(currencyCode, out var currency) ? currency!.MinorUnits : 2;
        var format = "F" + minorUnits.ToString(CultureInfo.InvariantCulture);
        return value => value.ToString(format, CultureInfo.InvariantCulture);
    }
}

using System.Globalization;
using Clutch.API.Api.Endpoints;
using Clutch.API.Api.ProblemDetails;
using Clutch.API.Domain.Dashboard;
using Clutch.API.Domain.Shared;
using Clutch.API.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Clutch.API.Application.Dashboard;

public sealed record CashDeltaResponse(
    IReadOnlyList<CashDeltaChartItem> Charts,
    IReadOnlyList<NetPositionItem> NetPositions);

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
    // asOf is the browser's local date, so it must be today somewhere: UTC-12 to UTC+14 (044 research R1).
    public static DateOnly ParseAsOf(string? value, TimeProvider timeProvider)
    {
        var date = QueryValue.Date(value, "asOf") ?? throw Invalid("Enter a date");
        var now = timeProvider.GetUtcNow().UtcDateTime;
        if (date < DateOnly.FromDateTime(now.AddHours(-12)) || date > DateOnly.FromDateTime(now.AddHours(14)))
        {
            throw Invalid("Enter today's date");
        }

        return date;
    }

    private static ApiProblemException Invalid(string message) =>
        new(
            StatusCodes.Status400BadRequest,
            "The cash at bank request is invalid.",
            "Correct the named values and try again.",
            new Dictionary<string, string[]> { ["asOf"] = [message] });
}

// Logs carry counts and status codes only: amounts and descriptions are financial data.
public sealed class CashAtBankDeltaService(
    AppDbContext dbContext,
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
            var owned = dbContext.Accounts
                .AsNoTracking()
                .Where(account => account.OwnerUserId == ownerUserId);
            var accounts = await owned
                .Select(account => new CashAccount(account.Id, account.CurrencyCode))
                .ToListAsync(cancellationToken);
            var balances = await dbContext.Transactions
                .AsNoTracking()
                .Where(transaction => transaction.Balance != null
                    && transaction.TransactionDate <= date
                    && owned.Any(account => account.Id == transaction.AccountId))
                .Select(transaction => new CashBalance(
                    transaction.AccountId,
                    transaction.TransactionDate,
                    transaction.Sequence,
                    transaction.Balance!.Value))
                .ToListAsync(cancellationToken);
            var available = await dbContext.AccountAvailableBalances
                .AsNoTracking()
                .Where(balance => balance.BalanceDate <= date
                    && owned.Any(account => account.Id == balance.AccountId))
                .Select(balance => new CashAvailable(balance.AccountId, balance.BalanceDate, balance.Amount))
                .ToListAsync(cancellationToken);

            var ownedAssets = dbContext.Assets
                .AsNoTracking()
                .Where(asset => asset.OwnerUserId == ownerUserId);
            var assets = await ownedAssets
                .Select(asset => new NetPositionAsset(asset.Id, asset.CurrencyCode))
                .ToListAsync(cancellationToken);
            var valuations = await dbContext.AssetValuations
                .AsNoTracking()
                .Where(valuation => valuation.ValuationDate <= date
                    && ownedAssets.Any(asset => asset.Id == valuation.AssetId))
                .Select(valuation => new NetPositionValuation(
                    valuation.AssetId,
                    valuation.ValuationDate,
                    valuation.Value))
                .ToListAsync(cancellationToken);

            var charts = CashAtBankDelta.Calculate(accounts, balances, available, date)
                .Select(ToItem)
                .ToList();
            var netPositions = NetPosition.Calculate(accounts, balances, available, assets, valuations, date)
                .Select(ToItem)
                .ToList();
            outcome = "success";
            logger.LogInformation(
                "Cash at bank deltas were read with {ChartCount} charts and {NetPositionCount} net positions.",
                charts.Count,
                netPositions.Count);
            return new CashDeltaResponse(charts, netPositions);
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

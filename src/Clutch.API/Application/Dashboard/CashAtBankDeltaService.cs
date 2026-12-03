using System.Globalization;
using Clutch.API.Api.Endpoints;
using Clutch.API.Api.ProblemDetails;
using Clutch.API.Domain.Dashboard;
using Clutch.API.Domain.Shared;
using Clutch.API.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Clutch.API.Application.Dashboard;

public sealed record CashDeltaResponse(IReadOnlyList<CashDeltaChartItem> Charts);

public sealed record CashDeltaChartItem(
    string CurrencyCode,
    IReadOnlyList<CashDeltaAccountItem> Accounts,
    IReadOnlyList<CashDeltaMonthItem> Months);

public sealed record CashDeltaAccountItem(Guid Id, string Description);

public sealed record CashDeltaMonthItem(
    string Month,
    string Total,
    string Delta,
    IReadOnlyList<CashDeltaValueItem> Accounts);

public sealed record CashDeltaValueItem(Guid AccountId, string? AvailableBalance, string? Balance);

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
                .Select(account => new CashAccount(account.Id, account.Description, account.CurrencyCode))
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

            var charts = CashAtBankDelta.Calculate(accounts, balances, available, date)
                .Select(ToItem)
                .ToList();
            outcome = "success";
            logger.LogInformation("Cash at bank deltas were read with {ChartCount} charts.", charts.Count);
            return new CashDeltaResponse(charts);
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
        var minorUnits = Currency.TryGet(chart.CurrencyCode, out var currency) ? currency!.MinorUnits : 2;
        var format = "F" + minorUnits.ToString(CultureInfo.InvariantCulture);
        string Amount(decimal value) => value.ToString(format, CultureInfo.InvariantCulture);
        return new CashDeltaChartItem(
            chart.CurrencyCode,
            chart.Accounts.Select(account => new CashDeltaAccountItem(account.Id, account.Description)).ToList(),
            chart.Months
                .Select(month => new CashDeltaMonthItem(
                    month.Month.ToString("yyyy-MM", CultureInfo.InvariantCulture),
                    Amount(month.Total),
                    Amount(month.Delta),
                    month.Accounts
                        .Select(value => new CashDeltaValueItem(
                            value.AccountId,
                            value.AvailableBalance is { } available ? Amount(available) : null,
                            value.Balance is { } balance ? Amount(balance) : null))
                        .ToList()))
                .ToList());
    }
}

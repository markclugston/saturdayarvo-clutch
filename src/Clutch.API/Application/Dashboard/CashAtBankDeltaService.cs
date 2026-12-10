using System.Globalization;
using Clutch.API.Api.Endpoints;
using Clutch.API.Api.ProblemDetails;
using Clutch.API.Domain.Dashboard;
using Clutch.API.Domain.Shared;

namespace Clutch.API.Application.Dashboard;

public sealed record CashDeltaResponse(IReadOnlyList<CashDeltaChartItem> Charts);

// Also the month shape of the Balance Sheet response.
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

            var charts = CashAtBankDelta.Calculate(accounts, rows.Balances, rows.Available, date)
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
        var amount = AmountFormatter(chart.CurrencyCode);
        return new CashDeltaChartItem(
            chart.CurrencyCode,
            chart.Months
                .Select(month => new CashDeltaMonthItem(
                    month.Month.ToString("yyyy-MM", CultureInfo.InvariantCulture),
                    amount(month.Total),
                    amount(month.Delta)))
                .ToList());
    }

    // Amounts are written to the currency's minor units.
    private static Func<decimal, string> AmountFormatter(string currencyCode)
    {
        var minorUnits = Currency.TryGet(currencyCode, out var currency) ? currency!.MinorUnits : 2;
        var format = "F" + minorUnits.ToString(CultureInfo.InvariantCulture);
        return value => value.ToString(format, CultureInfo.InvariantCulture);
    }
}

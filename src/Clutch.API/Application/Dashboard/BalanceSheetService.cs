using System.Globalization;
using Clutch.API.Api.ProblemDetails;
using Clutch.API.Domain.Dashboard;
using Clutch.API.Domain.Shared;

namespace Clutch.API.Application.Dashboard;

public sealed record BalanceSheetResponse(string Month, IReadOnlyList<BalanceSheetItem> Sheets);

public sealed record BalanceSheetItem(
    string CurrencyCode,
    NetPositionMonthItem Latest,
    NetPositionMonthItem? Prior,
    IReadOnlyList<BalanceSheetLineItem> Assets,
    IReadOnlyList<BalanceSheetLineItem> Liabilities,
    IReadOnlyList<BalanceSheetTrendItem> Trend);

public sealed record BalanceSheetLineItem(string Kind, Guid? Id, string Name, string Amount);

public sealed record BalanceSheetTrendItem(
    string Month,
    string? TotalAssets,
    string? TotalLiabilities,
    string? NetPosition);

// Logs carry counts and status codes only: amounts, names and descriptions are financial data.
public sealed class BalanceSheetService(
    MonthEndData monthEndData,
    TimeProvider timeProvider,
    ILogger<BalanceSheetService> logger)
{
    private const string InvalidTitle = "The balance sheet request is invalid.";

    public async Task<BalanceSheetResponse> GetAsync(
        string ownerUserId,
        string? asOf,
        CancellationToken cancellationToken)
    {
        var started = BalanceSheetMetrics.Start();
        var outcome = "failure";
        try
        {
            var date = AsOfDate.Parse(asOf, timeProvider, InvalidTitle);
            var rows = await monthEndData.ReadAsync(ownerUserId, date, cancellationToken);
            var sheets = BalanceSheet.Calculate(
                    rows.Accounts
                        .Select(account => new BalanceSheetAccount(account.Id, account.Description, account.CurrencyCode))
                        .ToList(),
                    rows.Balances,
                    rows.Available,
                    rows.Assets
                        .Select(asset => new BalanceSheetAsset(asset.Id, asset.Name, asset.CurrencyCode))
                        .ToList(),
                    rows.Valuations,
                    date)
                .Select(ToItem)
                .ToList();
            outcome = "success";
            logger.LogInformation("A balance sheet was read with {SheetCount} sheets.", sheets.Count);
            return new BalanceSheetResponse(sheets[0].Latest.Month, sheets);
        }
        catch (ApiProblemException exception)
        {
            outcome = "invalid";
            logger.LogInformation(
                "A balance sheet read was rejected with status {StatusCode}.",
                exception.StatusCode);
            throw;
        }
        finally
        {
            BalanceSheetMetrics.RecordRead(outcome, started);
        }
    }

    private static BalanceSheetItem ToItem(BalanceSheet sheet)
    {
        var amount = AmountFormatter(sheet.CurrencyCode);
        NetPositionMonthItem Month(MonthEndNetPosition position) => new(
            MonthText(position.Month),
            amount(position.TotalAssets),
            amount(position.TotalLiabilities),
            amount(position.Net));
        BalanceSheetLineItem Line(BalanceSheetLine line) => new(
            line.Kind switch
            {
                BalanceSheetLineKind.Asset => "asset",
                BalanceSheetLineKind.Savings => "savings",
                _ => "account",
            },
            line.Id,
            line.Name,
            amount(line.Amount));
        var firstTrendMonth = sheet.Latest.Month.AddMonths(1 - sheet.Trend.Count);

        return new BalanceSheetItem(
            sheet.CurrencyCode,
            Month(sheet.Latest),
            sheet.Prior is null ? null : Month(sheet.Prior),
            sheet.AssetLines.Select(Line).ToList(),
            sheet.LiabilityLines.Select(Line).ToList(),
            sheet.Trend
                .Select((position, index) => new BalanceSheetTrendItem(
                    MonthText(firstTrendMonth.AddMonths(index)),
                    position is null ? null : amount(position.TotalAssets),
                    position is null ? null : amount(position.TotalLiabilities),
                    position is null ? null : amount(position.Net)))
                .ToList());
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

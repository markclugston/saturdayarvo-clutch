using System.Globalization;
using Clutch.API.Api.ProblemDetails;
using Clutch.API.Domain.Dashboard;
using Clutch.API.Domain.Shared;

namespace Clutch.API.Application.Dashboard;

public sealed record BalanceSheetResponse(
    string Month,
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
            var sheet = BalanceSheet.Calculate(
                rows.Accounts
                    .Select(account => new BalanceSheetAccount(account.Id, account.Description))
                    .ToList(),
                rows.Balances,
                rows.Available,
                rows.Assets
                    .Select(asset => new BalanceSheetAsset(asset.Id, asset.Name))
                    .ToList(),
                rows.Valuations,
                date);
            var response = ToResponse(sheet);
            outcome = "success";
            logger.LogInformation(
                "A balance sheet was read with {LineCount} lines.",
                response.Assets.Count + response.Liabilities.Count);
            return response;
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

    private static BalanceSheetResponse ToResponse(BalanceSheet sheet)
    {
        Func<decimal, string> amount = AmountPrecision.Format;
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

        return new BalanceSheetResponse(
            MonthText(sheet.Latest.Month),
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
}

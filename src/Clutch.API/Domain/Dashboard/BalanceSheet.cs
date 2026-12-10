using Clutch.API.Domain.Assets;

namespace Clutch.API.Domain.Dashboard;

// An account with the description a liability line shows.
public sealed record BalanceSheetAccount(Guid Id, string Description, string CurrencyCode);

// An asset with the name an asset line shows.
public sealed record BalanceSheetAsset(Guid Id, string Name, string CurrencyCode);

public enum BalanceSheetLineKind
{
    Asset,
    Savings,
    Account,
}

// Id is the asset's id for an Asset line, the account's id for an Account line, and null for Savings.
// Amount is never negative: a liability holds its account value negated.
public sealed record BalanceSheetLine(BalanceSheetLineKind Kind, Guid? Id, string Name, decimal Amount);

// Trend holds a month end for every month from the first data (at least 13 months) to Latest, oldest first;
// a month before the currency's first data is null.
public sealed record BalanceSheet(
    string CurrencyCode,
    MonthEndNetPosition Latest,
    MonthEndNetPosition? Prior,
    IReadOnlyList<BalanceSheetLine> AssetLines,
    IReadOnlyList<BalanceSheetLine> LiabilityLines,
    IReadOnlyList<MonthEndNetPosition?> Trend)
{
    // The trend is never shorter than this, so a new user still sees a year of axis.
    public const int MinTrendMonths = 13;

    // The sheet shown when no currency has data, in the first supported currency as Savings is (064 research R3).
    private const string DefaultCurrencyCode = "AUD";

    // One sheet per currency with data by the latest month end, ordered by code. Currencies are never combined.
    // Totals and the trend come from NetPosition, so they cannot differ from the Dashboard's.
    public static IReadOnlyList<BalanceSheet> Calculate(
        IReadOnlyList<BalanceSheetAccount> accounts,
        IReadOnlyList<CashBalance> balances,
        IReadOnlyList<CashAvailable> available,
        IReadOnlyList<BalanceSheetAsset> assets,
        IReadOnlyList<NetPositionValuation> valuations,
        DateOnly asOf)
    {
        var cashAccounts = accounts.Select(account => new CashAccount(account.Id, account.CurrencyCode)).ToList();
        var netAssets = assets.Select(asset => new NetPositionAsset(asset.Id, asset.CurrencyCode)).ToList();
        var latestMonth = new DateOnly(asOf.Year, asOf.Month, 1).AddMonths(-1);

        var cards = NetPosition.Calculate(cashAccounts, balances, available, netAssets, valuations, asOf);
        if (cards.Count == 0)
        {
            return
            [
                new BalanceSheet(
                    DefaultCurrencyCode,
                    new MonthEndNetPosition(latestMonth, 0m, 0m),
                    null,
                    [],
                    [],
                    Enumerable.Repeat<MonthEndNetPosition?>(null, MinTrendMonths).ToList()),
            ];
        }

        // Each trend month is the latest month of a Net Position calculated as of the month after it.
        var trendMonths = TrendLength(latestMonth, balances, available, valuations);
        var trendCards = Enumerable.Range(0, trendMonths)
            .Select(index => NetPosition.Calculate(
                cashAccounts,
                balances,
                available,
                netAssets,
                valuations,
                latestMonth.AddMonths(index - trendMonths + 2)))
            .ToList();

        var end = latestMonth.AddMonths(1).AddDays(-1);
        var balancesByAccount = balances
            .Where(point => point.Date <= end)
            .OrderBy(point => point.Date)
            .ThenBy(point => point.Sequence)
            .ToLookup(point => point.AccountId, point => point.Balance);
        var availableByAccount = available
            .Where(point => point.Date <= end)
            .OrderBy(point => point.Date)
            .ToLookup(point => point.AccountId, point => point.Amount);
        var valueByAsset = valuations
            .Where(point => point.Date <= end)
            .GroupBy(point => point.AssetId)
            .ToDictionary(group => group.Key, group => group.MaxBy(point => point.Date).Value);

        return cards
            .Select(card =>
            {
                var accountValues = accounts
                    .Where(account => string.Equals(account.CurrencyCode, card.CurrencyCode, StringComparison.Ordinal))
                    .Select(account => (
                        Account: account,
                        Value: AccountValue.Of(
                            balancesByAccount[account.Id].Select(value => (decimal?)value).LastOrDefault(),
                            availableByAccount[account.Id].Select(value => (decimal?)value).LastOrDefault())))
                    .ToList();
                var assetLines = assets
                    .Where(asset => string.Equals(asset.CurrencyCode, card.CurrencyCode, StringComparison.Ordinal)
                        && valueByAsset.ContainsKey(asset.Id))
                    .Select(asset => new BalanceSheetLine(
                        BalanceSheetLineKind.Asset,
                        asset.Id,
                        asset.Name,
                        valueByAsset[asset.Id]))
                    .Append(new BalanceSheetLine(
                        BalanceSheetLineKind.Savings,
                        null,
                        Savings.Name,
                        Savings.Total(accountValues.Select(item => item.Value))));
                var liabilityLines = accountValues
                    .Where(item => item.Value < 0m)
                    .Select(item => new BalanceSheetLine(
                        BalanceSheetLineKind.Account,
                        item.Account.Id,
                        item.Account.Description,
                        -item.Value));

                return new BalanceSheet(
                    card.CurrencyCode,
                    card.Latest,
                    card.Prior,
                    Ordered(assetLines),
                    Ordered(liabilityLines),
                    trendCards
                        .Select(trend => trend.FirstOrDefault(item => item.CurrencyCode == card.CurrencyCode)?.Latest)
                        .ToList());
            })
            .ToList();
    }

    // Every month from the earliest balance, available balance or valuation to the latest month end, and at least a year.
    private static int TrendLength(
        DateOnly latestMonth,
        IReadOnlyList<CashBalance> balances,
        IReadOnlyList<CashAvailable> available,
        IReadOnlyList<NetPositionValuation> valuations)
    {
        var dates = balances.Select(point => point.Date)
            .Concat(available.Select(point => point.Date))
            .Concat(valuations.Select(point => point.Date))
            .ToList();
        if (dates.Count == 0)
        {
            return MinTrendMonths;
        }

        var first = dates.Min();
        var months = ((latestMonth.Year - first.Year) * 12) + latestMonth.Month - first.Month + 1;
        return Math.Max(MinTrendMonths, months);
    }

    // Largest first, then by name, then by id, so ties keep a stable order.
    // Savings has no id and sorts as Guid.Empty does.
    private static List<BalanceSheetLine> Ordered(IEnumerable<BalanceSheetLine> lines) => lines
        .OrderByDescending(line => line.Amount)
        .ThenBy(line => line.Name, StringComparer.Ordinal)
        .ThenBy(line => line.Id ?? Guid.Empty)
        .ToList();
}

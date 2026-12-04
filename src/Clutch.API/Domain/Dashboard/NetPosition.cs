namespace Clutch.API.Domain.Dashboard;

public sealed record NetPositionAsset(Guid Id, string CurrencyCode);

// At most one per asset and date.
public readonly record struct NetPositionValuation(Guid AssetId, DateOnly Date, decimal Value);

// Month is the first day of the month; liabilities are held as a positive amount.
public sealed record MonthEndNetPosition(DateOnly Month, decimal TotalAssets, decimal TotalLiabilities)
{
    public decimal Net => TotalAssets - TotalLiabilities;
}

// Prior is null when there is no data by the end of that month.
public sealed record NetPositionCard(string CurrencyCode, MonthEndNetPosition Latest, MonthEndNetPosition? Prior);

// Pure month-end totals of what is owned and owed (049 data-model.md).
public static class NetPosition
{
    // One card per currency with data by the latest month end, ordered by code. Currencies are never combined.
    public static IReadOnlyList<NetPositionCard> Calculate(
        IReadOnlyList<CashAccount> accounts,
        IReadOnlyList<CashBalance> balances,
        IReadOnlyList<CashAvailable> available,
        IReadOnlyList<NetPositionAsset> assets,
        IReadOnlyList<NetPositionValuation> valuations,
        DateOnly asOf)
    {
        // asOf's month has not ended: the latest month is the one before it.
        var latest = new DateOnly(asOf.Year, asOf.Month, 1).AddMonths(-1);
        var prior = latest.AddMonths(-1);
        var latestEnd = EndOf(latest);
        var priorEnd = EndOf(prior);

        var balancesByAccount = balances
            .OrderBy(point => point.Date)
            .ThenBy(point => point.Sequence)
            .ToLookup(point => point.AccountId, point => (point.Date, Value: point.Balance));
        var availableByAccount = available
            .OrderBy(point => point.Date)
            .ToLookup(point => point.AccountId, point => (point.Date, Value: point.Amount));
        var valuationsByAsset = valuations
            .OrderBy(point => point.Date)
            .ToLookup(point => point.AssetId, point => (point.Date, point.Value));
        var accountsByCurrency = accounts.ToLookup(account => account.CurrencyCode, StringComparer.Ordinal);
        var assetsByCurrency = assets.ToLookup(asset => asset.CurrencyCode, StringComparer.Ordinal);

        var cards = new List<NetPositionCard>();
        var codes = accounts.Select(account => account.CurrencyCode)
            .Concat(assets.Select(asset => asset.CurrencyCode))
            .Distinct(StringComparer.Ordinal)
            .Order(StringComparer.Ordinal);
        foreach (var code in codes)
        {
            var held = accountsByCurrency[code]
                .Select(account => (
                    Balances: new MonthEndSeries(balancesByAccount[account.Id].ToList()),
                    Available: new MonthEndSeries(availableByAccount[account.Id].ToList())))
                .ToList();
            var owned = assetsByCurrency[code]
                .Select(asset => new MonthEndSeries(valuationsByAsset[asset.Id].ToList()))
                .ToList();
            var first = held
                .SelectMany(account => new[] { account.Balances.First, account.Available.First })
                .Concat(owned.Select(series => series.First))
                .Min();
            if (first is null || first > latestEnd)
            {
                continue;
            }

            MonthEndNetPosition At(DateOnly month)
            {
                var end = EndOf(month);
                var accountValues = held
                    .Select(account => AccountValue(account.Balances.ValueAt(end), account.Available.ValueAt(end)))
                    .ToList();
                return new MonthEndNetPosition(
                    month,
                    owned.Sum(series => series.ValueAt(end) ?? 0m)
                        + accountValues.Where(value => value > 0m).Sum(),
                    -accountValues.Where(value => value < 0m).Sum());
            }

            // The series are read forwards, so the prior month comes first.
            var before = first <= priorEnd ? At(prior) : null;
            cards.Add(new NetPositionCard(code, At(latest), before));
        }

        return cards;
    }

    private static DateOnly EndOf(DateOnly month) => month.AddMonths(1).AddDays(-1);

    // The available amount is added only to a negative balance.
    private static decimal AccountValue(decimal? balance, decimal? available)
    {
        var value = balance ?? 0m;
        return value < 0m ? value + (available ?? 0m) : value;
    }
}

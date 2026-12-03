namespace Clutch.API.Domain.Dashboard;

public sealed record CashAccount(Guid Id, string Description, string CurrencyCode);

// The balance recorded on one transaction; transactions without one are never passed in.
public readonly record struct CashBalance(Guid AccountId, DateOnly Date, int Sequence, decimal Balance);

public readonly record struct CashAvailable(Guid AccountId, DateOnly Date, decimal Amount);

// An account's latest values on or before a month end.
public sealed record CashAccountValue(Guid AccountId, decimal? AvailableBalance, decimal? Balance);

// Month is the first day of the month. Accounts are in the chart's account order.
public sealed record CashDeltaMonth(
    DateOnly Month,
    decimal Total,
    decimal Delta,
    IReadOnlyList<CashAccountValue> Accounts);

public sealed record CashDeltaChart(
    string CurrencyCode,
    IReadOnlyList<CashAccount> Accounts,
    IReadOnlyList<CashDeltaMonth> Months);

// Pure month-end and delta calculation (044 data-model.md; 046 FR-009). Balances are read, never calculated from amounts.
public static class CashAtBankDelta
{
    // One chart per currency, ordered by code. asOf's month has not ended, so it is not charted.
    public static IReadOnlyList<CashDeltaChart> Calculate(
        IReadOnlyList<CashAccount> accounts,
        IReadOnlyList<CashBalance> balances,
        IReadOnlyList<CashAvailable> available,
        DateOnly asOf)
    {
        var balancesByAccount = balances
            .Where(point => point.Date <= asOf)
            .OrderBy(point => point.Date)
            .ThenBy(point => point.Sequence)
            .ToLookup(point => point.AccountId, point => (point.Date, Value: point.Balance));
        var availableByAccount = available
            .Where(point => point.Date <= asOf)
            .OrderBy(point => point.Date)
            .ToLookup(point => point.AccountId, point => (point.Date, Value: point.Amount));

        return accounts
            .GroupBy(account => account.CurrencyCode, StringComparer.Ordinal)
            .OrderBy(group => group.Key, StringComparer.Ordinal)
            .Select(group =>
            {
                var ordered = group
                    .OrderBy(account => account.Description, StringComparer.OrdinalIgnoreCase)
                    .ThenBy(account => account.Id)
                    .ToList();
                var series = ordered
                    .Select(account => (
                        account.Id,
                        Balances: new Series(balancesByAccount[account.Id].ToList()),
                        Available: new Series(availableByAccount[account.Id].ToList())))
                    .ToList();
                return new CashDeltaChart(group.Key, ordered, Months(series, asOf));
            })
            .ToList();
    }

    // From the month after the first month with data through the month before asOf's, none skipped.
    private static List<CashDeltaMonth> Months(
        IReadOnlyList<(Guid Id, Series Balances, Series Available)> accounts,
        DateOnly asOf)
    {
        var months = new List<CashDeltaMonth>();
        var firstDates = accounts
            .SelectMany(account => new[] { account.Balances.First, account.Available.First })
            .OfType<DateOnly>()
            .ToList();
        if (firstDates.Count == 0)
        {
            return months;
        }

        var first = firstDates.Min();
        var current = new DateOnly(asOf.Year, asOf.Month, 1);
        decimal? previous = null;
        for (var month = new DateOnly(first.Year, first.Month, 1); month < current; month = month.AddMonths(1))
        {
            var end = month.AddMonths(1).AddDays(-1);
            var values = accounts
                .Select(account => new CashAccountValue(
                    account.Id,
                    account.Available.ValueAt(end),
                    account.Balances.ValueAt(end)))
                .ToList();
            var total = values.Sum(Counted);
            if (previous is { } prior)
            {
                months.Add(new CashDeltaMonth(month, total, total - prior, values));
            }

            previous = total;
        }

        return months;
    }

    // A negative balance with no available amount is a loan: only its redraw, the available amount, is cash.
    private static decimal Counted(CashAccountValue value) =>
        value.AvailableBalance ?? Math.Max(value.Balance ?? 0m, 0m);

    // Date-ordered points read forwards: each call must ask for a later date than the last.
    private sealed class Series(IReadOnlyList<(DateOnly Date, decimal Value)> points)
    {
        private int _next;

        public DateOnly? First => points.Count == 0 ? null : points[0].Date;

        public decimal? ValueAt(DateOnly end)
        {
            while (_next < points.Count && points[_next].Date <= end)
            {
                _next++;
            }

            return _next == 0 ? null : points[_next - 1].Value;
        }
    }
}

using Clutch.API.Domain.Transactions;

namespace Clutch.API.Domain.Dashboard;

// An account linked to an asset, with the descriptions of its rule (empty for an expense account that counts everything).
public sealed record NetPositionLinkedAccount(Guid AccountId, string CurrencyCode, IReadOnlyList<string> Descriptions);

public sealed record NetPositionAssetRules(
    Guid AssetId,
    string Name,
    string CurrencyCode,
    IReadOnlyList<NetPositionLinkedAccount> IncomeAccounts,
    IReadOnlyList<NetPositionLinkedAccount> ExpenseAccounts);

public readonly record struct NetPositionTransaction(
    Guid AccountId,
    DateOnly Date,
    string Description,
    decimal Amount,
    TransactionDirection Direction);

// Month is the first day of the month; Position accumulates every earlier month and this one.
public sealed record AssetNetPositionMonth(DateOnly Month, decimal Position, decimal Income, decimal Expense);

public sealed record AssetLatestValuation(decimal Value, DateOnly Date);

public sealed record AssetNetPositionCard(
    string Name,
    string CurrencyCode,
    AssetLatestValuation? LatestValuation,
    IReadOnlyList<AssetNetPositionMonth> Months,
    decimal Debt);

// Pure running net position per asset (058 data-model.md): income less expense, accumulated by month.
public static class AssetNetPosition
{
    // One card per qualifying asset, ordered by name. asOf's month has not ended, so it is not counted.
    public static IReadOnlyList<AssetNetPositionCard> Calculate(
        IReadOnlyList<NetPositionAssetRules> assets,
        IReadOnlyList<NetPositionTransaction> transactions,
        IReadOnlyList<NetPositionValuation> valuations,
        DateOnly asOf,
        IReadOnlyList<CashBalance>? balances = null)
    {
        var latestBalance = (balances ?? [])
            .Where(point => point.Date <= asOf)
            .GroupBy(point => point.AccountId)
            .ToDictionary(
                group => group.Key,
                group => group.OrderBy(point => point.Date).ThenBy(point => point.Sequence).Last().Balance);
        var current = new DateOnly(asOf.Year, asOf.Month, 1);
        var byAccount = transactions
            .Where(transaction => transaction.Date < current)
            .ToLookup(transaction => transaction.AccountId);
        var valuationsByAsset = valuations.ToLookup(valuation => valuation.AssetId);

        var cards = new List<AssetNetPositionCard>();
        foreach (var asset in assets)
        {
            var income = asset.IncomeAccounts.Where(account => account.CurrencyCode == asset.CurrencyCode).ToList();
            var expense = asset.ExpenseAccounts.Where(account => account.CurrencyCode == asset.CurrencyCode).ToList();
            if (!Qualifies(income, expense))
            {
                continue;
            }

            var latest = valuationsByAsset[asset.AssetId]
                .OrderByDescending(valuation => valuation.Date)
                .Select(valuation => new AssetLatestValuation(valuation.Value, valuation.Date))
                .FirstOrDefault();
            cards.Add(new AssetNetPositionCard(
                asset.Name,
                asset.CurrencyCode,
                latest,
                Months(income, expense, byAccount, current),
                Debt(expense, latestBalance)));
        }

        return cards
            .OrderBy(card => card.Name, StringComparer.OrdinalIgnoreCase)
            .ThenBy(card => card.Name, StringComparer.Ordinal)
            .ToList();
    }

    // What the expense accounts without descriptions (the loan accounts) owe: each one's latest balance when
    // negative, and nothing when positive. Zero or less.
    private static decimal Debt(
        IReadOnlyList<NetPositionLinkedAccount> expense,
        IReadOnlyDictionary<Guid, decimal> latestBalance) =>
        expense
            .Where(account => account.Descriptions.Count == 0)
            .Sum(account => Math.Min(latestBalance.GetValueOrDefault(account.AccountId), 0m));

    // Both sides present, every income account has a description, and an account on both sides has
    // expense descriptions (without them it would claim every transaction, income included).
    private static bool Qualifies(
        IReadOnlyList<NetPositionLinkedAccount> income,
        IReadOnlyList<NetPositionLinkedAccount> expense) =>
        income.Count > 0
        && expense.Count > 0
        && income.All(account => account.Descriptions.Count > 0)
        && expense.All(account => account.Descriptions.Count > 0 || income.All(each => each.AccountId != account.AccountId));

    private static List<AssetNetPositionMonth> Months(
        IReadOnlyList<NetPositionLinkedAccount> incomeAccounts,
        IReadOnlyList<NetPositionLinkedAccount> expenseAccounts,
        ILookup<Guid, NetPositionTransaction> byAccount,
        DateOnly current)
    {
        var income = new Dictionary<DateOnly, decimal>();
        var expense = new Dictionary<DateOnly, decimal>();
        void Add(Dictionary<DateOnly, decimal> totals, DateOnly date, decimal amount)
        {
            var month = new DateOnly(date.Year, date.Month, 1);
            totals[month] = totals.GetValueOrDefault(month) + amount;
        }

        DateOnly? first = null;
        void Seen(DateOnly date)
        {
            var month = new DateOnly(date.Year, date.Month, 1);
            if (first is null || month < first)
            {
                first = month;
            }
        }

        foreach (var account in incomeAccounts)
        {
            // Income counts deposits only: a matching withdrawal is neither income nor expense.
            foreach (var transaction in byAccount[account.AccountId]
                .Where(each => each.Direction == TransactionDirection.Incoming && Matches(account, each)))
            {
                Seen(transaction.Date);
                Add(income, transaction.Date, transaction.Amount);
            }
        }

        foreach (var account in expenseAccounts)
        {
            // A transaction an income entry of the same account matches counts once, as income.
            var shared = incomeAccounts.Where(each => each.AccountId == account.AccountId).ToList();
            // With descriptions an expense account counts withdrawals; with none (a loan account) it counts
            // every incoming transaction. Either way the other direction counts nothing.
            var counted = account.Descriptions.Count > 0 ? TransactionDirection.Outgoing : TransactionDirection.Incoming;
            foreach (var transaction in byAccount[account.AccountId]
                .Where(each => each.Direction == counted
                    && Matches(account, each)
                    && !shared.Any(income => each.Direction == TransactionDirection.Incoming && Matches(income, each))))
            {
                Seen(transaction.Date);
                Add(expense, transaction.Date, transaction.Amount);
            }
        }

        var months = new List<AssetNetPositionMonth>();
        if (first is not { } start)
        {
            return months;
        }

        var position = 0m;
        for (var month = start; month < current; month = month.AddMonths(1))
        {
            var monthIncome = income.GetValueOrDefault(month);
            var monthExpense = expense.GetValueOrDefault(month);
            position += monthIncome - monthExpense;
            months.Add(new AssetNetPositionMonth(month, position, monthIncome, monthExpense));
        }

        return months;
    }

    // No descriptions means every transaction (an expense account only; income without one never qualifies).
    private static bool Matches(NetPositionLinkedAccount account, NetPositionTransaction transaction) =>
        account.Descriptions.Count == 0
        || account.Descriptions.Any(description =>
            transaction.Description.Contains(description, StringComparison.OrdinalIgnoreCase));
}

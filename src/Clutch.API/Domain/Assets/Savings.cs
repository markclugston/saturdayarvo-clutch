namespace Clutch.API.Domain.Assets;

// The account value rule of 049, shared by Savings and Net Position (050 data-model.md).
public static class AccountValue
{
    // The available amount is added only to a negative balance.
    public static decimal Of(decimal? balance, decimal? available)
    {
        var value = balance ?? 0m;
        return balance is < 0m ? value + (available ?? 0m) : value;
    }
}

// One account's latest balance and available amount; null where it has none.
public sealed record SavingsAccount(
    decimal? Balance,
    DateOnly? BalanceDate,
    decimal? Available,
    DateOnly? AvailableDate);

// AsOf is the latest date of the data counted; null when no account counts.
public sealed record SavingsLine(decimal Amount, DateOnly? AsOf);

// The system asset: calculated from the accounts every time and never stored (050 FR-003, FR-011).
public static class Savings
{
    public const string Name = "Savings";

    // One line across every account; zero and undated when none counts.
    public static SavingsLine Calculate(IReadOnlyList<SavingsAccount> accounts) =>
        new(
            Total(accounts.Select(ValueOf)),
            accounts
                .Where(account => ValueOf(account) > 0m)
                .SelectMany(account => new[] { account.BalanceDate, account.AvailableDate })
                .Max());

    // Only money clear of debt counts, so the total is never negative.
    public static decimal Total(IEnumerable<decimal> accountValues) =>
        accountValues.Where(value => value > 0m).Sum();

    private static decimal ValueOf(SavingsAccount account) =>
        AccountValue.Of(account.Balance, account.Available);
}

using Clutch.API.Domain.Assets;

namespace Clutch.API.Tests.Unit.Assets;

public sealed class SavingsTests
{
    private static DateOnly Day(int day) => new(2026, 11, day);

    private static SavingsAccount Account(
        int? balance,
        int? available = null,
        string currency = "AUD",
        int balanceDay = 1,
        int availableDay = 1) =>
        new(
            currency,
            balance,
            balance is null ? null : Day(balanceDay),
            available,
            available is null ? null : Day(availableDay));

    [Theory]
    [InlineData(null, 2_000, 0)]
    [InlineData(null, null, 0)]
    [InlineData(0, 900, 0)]
    [InlineData(3_000, null, 3_000)]
    [InlineData(3_000, 900, 3_000)]
    [InlineData(-200, null, -200)]
    [InlineData(-1_000, 1_500, 500)]
    [InlineData(-500_000, 40_000, -460_000)]
    public void Account_value_adds_the_available_amount_only_to_a_negative_balance(
        int? balance,
        int? available,
        int expected) =>
        Assert.Equal(expected, AccountValue.Of(balance, available));

    [Theory]
    [InlineData(null, null, 0)]
    [InlineData(-1_000, 1_500, 500)]
    [InlineData(-500_000, 40_000, 0)]
    [InlineData(3_000, null, 3_000)]
    [InlineData(3_000, 900, 3_000)]
    [InlineData(0, null, 0)]
    [InlineData(-200, null, 0)]
    public void Each_edge_case_gives_the_hand_worked_amount(int? balance, int? available, int expected)
    {
        var line = Assert.Single(Savings.Calculate([Account(balance, available)]));

        Assert.Equal("AUD", line.CurrencyCode);
        Assert.Equal(expected, line.Amount);
    }

    [Fact]
    public void Values_above_zero_are_summed_to_the_cent()
    {
        var line = Assert.Single(Savings.Calculate(
        [
            new SavingsAccount("AUD", 3_000.01m, Day(1), null, null),
            Account(-1_000, 1_500),
            Account(-200),
            Account(-500_000, 40_000),
        ]));

        Assert.Equal(3_500.01m, line.Amount);
    }

    [Fact]
    public void No_accounts_give_one_empty_aud_line()
    {
        Assert.Equal([new SavingsLine("AUD", 0m, null)], Savings.Calculate([]));
    }

    [Fact]
    public void Each_currency_held_has_its_own_line_ordered_by_code()
    {
        var lines = Savings.Calculate(
            [Account(5, currency: "USD"), Account(-1, currency: "JPY"), Account(7, currency: "USD")]);

        Assert.Equal(
            [new SavingsLine("JPY", 0m, null), new SavingsLine("USD", 12m, Day(1))],
            lines);
    }

    [Fact]
    public void The_date_is_the_latest_used_by_a_counted_account()
    {
        var line = Assert.Single(Savings.Calculate(
        [
            Account(100, balanceDay: 3),
            Account(-10, 20, balanceDay: 2, availableDay: 5),
            Account(-500, balanceDay: 9),
        ]));

        Assert.Equal(Day(5), line.AsOf);
    }

    [Fact]
    public void Total_sums_only_values_above_zero() =>
        Assert.Equal(15m, Savings.Total([10m, -4m, 0m, 5m]));
}

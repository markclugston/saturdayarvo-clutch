using Clutch.API.Domain.Dashboard;

namespace Clutch.API.Tests.Unit.Dashboard;

public sealed class NetPositionTests
{
    private static readonly Guid First = Guid.Parse("00000000-0000-0000-0000-000000000001");
    private static readonly Guid Second = Guid.Parse("00000000-0000-0000-0000-000000000002");
    private static readonly Guid House = Guid.Parse("00000000-0000-0000-0000-000000000003");
    private static readonly Guid Car = Guid.Parse("00000000-0000-0000-0000-000000000004");

    // The latest month is April 2026 and the prior one March.
    private static readonly DateOnly AsOf = new(2026, 5, 20);

    private static DateOnly Day(int month, int day) => new(2026, month, day);

    private static CashAccount Account(Guid id, string currency = "AUD") => new(id, currency);

    private static CashBalance Balance(Guid id, int month, int day, decimal amount, int sequence = 1) =>
        new(id, Day(month, day), sequence, amount);

    private static CashAvailable Available(Guid id, int month, int day, decimal amount) =>
        new(id, Day(month, day), amount);

    private static NetPositionAsset Asset(Guid id, string currency = "AUD") => new(id, currency);

    private static NetPositionValuation Valuation(Guid id, int month, int day, decimal value) =>
        new(id, Day(month, day), value);

    private static IReadOnlyList<NetPositionCard> Calculate(
        CashAccount[]? accounts = null,
        CashBalance[]? balances = null,
        CashAvailable[]? available = null,
        NetPositionAsset[]? assets = null,
        NetPositionValuation[]? valuations = null) =>
        NetPosition.Calculate(
            accounts ?? [], balances ?? [], available ?? [], assets ?? [], valuations ?? [], AsOf);

    [Theory]
    [InlineData(-500_000, 40_000, 0, 460_000)]
    [InlineData(-1_000, 1_500, 500, 0)]
    [InlineData(-200, null, 0, 200)]
    [InlineData(3_000, 900, 3_000, 0)]
    [InlineData(null, 2_000, 0, 0)]
    [InlineData(0, null, 0, 0)]
    public void Each_account_value_adds_to_one_total_or_neither(
        int? balance,
        int? available,
        int assets,
        int liabilities)
    {
        var card = Assert.Single(Calculate(
            [Account(First)],
            balance is { } b ? [Balance(First, 4, 1, b)] : [],
            available is { } a ? [Available(First, 4, 1, a)] : []));

        Assert.Equal(assets, card.Latest.TotalAssets);
        Assert.Equal(liabilities, card.Latest.TotalLiabilities);
        Assert.Equal(assets - liabilities, card.Latest.Net);
    }

    [Fact]
    public void The_spec_example_totals_both_month_ends_to_the_cent()
    {
        var card = Assert.Single(Calculate(
            [Account(First)],
            [Balance(First, 3, 31, -600_663.41m), Balance(First, 4, 30, -613_102.18m)],
            assets: [Asset(House)],
            valuations: [Valuation(House, 3, 1, 794_096.17m), Valuation(House, 4, 30, 842_317.56m)]));

        Assert.Equal(new MonthEndNetPosition(Day(4, 1), 842_317.56m, 613_102.18m), card.Latest);
        Assert.Equal(229_215.38m, card.Latest.Net);
        Assert.Equal(new MonthEndNetPosition(Day(3, 1), 794_096.17m, 600_663.41m), card.Prior);
        Assert.Equal(193_432.76m, card.Prior!.Net);
    }

    [Fact]
    public void Each_assets_latest_valuation_on_or_before_the_month_end_is_carried_forward()
    {
        var card = Assert.Single(Calculate(
            assets: [Asset(House), Asset(Car)],
            valuations:
            [
                Valuation(House, 1, 10, 100m),
                Valuation(House, 4, 30, 120m),
                Valuation(House, 5, 1, 999m),
                // No value yet at the prior month end.
                Valuation(Car, 4, 15, 30m),
            ]));

        Assert.Equal(150m, card.Latest.TotalAssets);
        Assert.Equal(100m, card.Prior!.TotalAssets);
    }

    [Fact]
    public void Balances_and_available_amounts_are_carried_forward_and_the_last_of_a_day_counts()
    {
        var card = Assert.Single(Calculate(
            [Account(First), Account(Second)],
            [
                Balance(First, 1, 31, -1_000m),
                Balance(Second, 2, 5, 300m, 2),
                Balance(Second, 2, 5, 200m, 1),
                Balance(Second, 5, 2, 999m),
            ],
            [Available(First, 2, 1, 100m), Available(First, 4, 10, 250m)]));

        Assert.Equal(300m, card.Latest.TotalAssets);
        Assert.Equal(750m, card.Latest.TotalLiabilities);
        Assert.Equal(900m, card.Prior!.TotalLiabilities);
    }

    // 050 User Story 4: accounts reach Total Assets once, through Savings.
    [Fact]
    public void Total_assets_is_the_other_assets_plus_savings_at_the_month_end()
    {
        var third = Guid.NewGuid();
        var fourth = Guid.NewGuid();

        var card = Assert.Single(Calculate(
            [Account(First), Account(Second), Account(third), Account(fourth)],
            [
                Balance(First, 4, 1, 3_000m),
                Balance(Second, 4, 1, -1_000m),
                Balance(third, 4, 1, -200m),
                Balance(fourth, 4, 1, -500_000m),
            ],
            [Available(Second, 4, 1, 1_500m), Available(fourth, 4, 1, 40_000m)],
            [Asset(House)],
            [Valuation(House, 4, 1, 10_000m)]));

        Assert.Equal(13_500m, card.Latest.TotalAssets);
        Assert.Equal(460_200m, card.Latest.TotalLiabilities);
    }

    [Fact]
    public void There_is_no_prior_month_without_data_by_its_end()
    {
        var card = Assert.Single(Calculate([Account(First)], [Balance(First, 4, 1, 10m)]));

        Assert.Equal(Day(4, 1), card.Latest.Month);
        Assert.Null(card.Prior);
    }

    [Fact]
    public void There_is_no_card_without_data_by_the_latest_month_end()
    {
        Assert.Empty(Calculate(
            [Account(First)],
            [Balance(First, 5, 1, 10m)],
            assets: [Asset(House)],
            valuations: [Valuation(House, 5, 2, 10m)]));
        Assert.Empty(Calculate([Account(First)], assets: [Asset(House)]));
    }

    [Fact]
    public void An_available_amount_alone_gives_a_card()
    {
        var card = Assert.Single(Calculate([Account(First)], available: [Available(First, 3, 1, 50m)]));

        Assert.Equal(0m, card.Latest.TotalAssets);
        Assert.NotNull(card.Prior);
    }

    [Fact]
    public void Currencies_are_kept_apart_in_code_order_including_one_with_assets_only()
    {
        var cards = Calculate(
            [Account(First, "USD")],
            [Balance(First, 4, 1, -40m)],
            assets: [Asset(House, "NZD"), Asset(Car, "USD")],
            valuations: [Valuation(House, 4, 1, 70m), Valuation(Car, 4, 1, 15m)]);

        Assert.Equal(["NZD", "USD"], cards.Select(card => card.CurrencyCode));
        Assert.Equal((70m, 0m), (cards[0].Latest.TotalAssets, cards[0].Latest.TotalLiabilities));
        Assert.Equal((15m, 40m), (cards[1].Latest.TotalAssets, cards[1].Latest.TotalLiabilities));
    }

    [Fact]
    public void January_compares_the_two_months_of_the_year_before()
    {
        var card = Assert.Single(NetPosition.Calculate(
            [Account(First)],
            [new CashBalance(First, new DateOnly(2025, 11, 30), 1, 5m)],
            [], [], [], new DateOnly(2026, 1, 1)));

        Assert.Equal(new DateOnly(2025, 12, 1), card.Latest.Month);
        Assert.Equal(new DateOnly(2025, 11, 1), card.Prior!.Month);
    }
}

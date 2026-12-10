using Clutch.API.Domain.Dashboard;

namespace Clutch.API.Tests.Unit.Dashboard;

public sealed class BalanceSheetTests
{
    private static readonly Guid First = Guid.Parse("00000000-0000-0000-0000-000000000001");
    private static readonly Guid Second = Guid.Parse("00000000-0000-0000-0000-000000000002");
    private static readonly Guid Third = Guid.Parse("00000000-0000-0000-0000-000000000003");
    private static readonly Guid House = Guid.Parse("00000000-0000-0000-0000-000000000011");
    private static readonly Guid Super = Guid.Parse("00000000-0000-0000-0000-000000000012");
    private static readonly Guid Shares = Guid.Parse("00000000-0000-0000-0000-000000000013");

    // The latest month is April 2026 and the prior one March.
    private static readonly DateOnly AsOf = new(2026, 5, 20);

    private static DateOnly Day(int month, int day) => new(2026, month, day);

    private static BalanceSheetAccount Account(Guid id, string description = "Everyday", string currency = "AUD") =>
        new(id, description, currency);

    private static CashBalance Balance(Guid id, int month, int day, decimal amount, int sequence = 1) =>
        new(id, Day(month, day), sequence, amount);

    private static CashAvailable Available(Guid id, int month, int day, decimal amount) =>
        new(id, Day(month, day), amount);

    private static BalanceSheetAsset Asset(Guid id, string name, string currency = "AUD") => new(id, name, currency);

    private static NetPositionValuation Valuation(Guid id, int month, int day, decimal value) =>
        new(id, Day(month, day), value);

    private static IReadOnlyList<BalanceSheet> Calculate(
        BalanceSheetAccount[]? accounts = null,
        CashBalance[]? balances = null,
        CashAvailable[]? available = null,
        BalanceSheetAsset[]? assets = null,
        NetPositionValuation[]? valuations = null) =>
        BalanceSheet.Calculate(
            accounts ?? [], balances ?? [], available ?? [], assets ?? [], valuations ?? [], AsOf);

    [Fact]
    public void Assets_and_a_liability_are_listed_with_their_month_end_amounts()
    {
        var sheet = Assert.Single(Calculate(
            [Account(First, "Home Loan Offset")],
            [Balance(First, 4, 30, -872_416.32m)],
            assets: [Asset(House, "Property"), Asset(Super, "Superannuation")],
            valuations: [Valuation(House, 4, 30, 2_574_842.80m), Valuation(Super, 4, 30, 654_280.55m)]));

        Assert.Equal(
            [
                new BalanceSheetLine(BalanceSheetLineKind.Asset, House, "Property", 2_574_842.80m),
                new BalanceSheetLine(BalanceSheetLineKind.Asset, Super, "Superannuation", 654_280.55m),
                new BalanceSheetLine(BalanceSheetLineKind.Savings, null, "Savings", 0m),
            ],
            sheet.AssetLines);
        Assert.Equal(
            [new BalanceSheetLine(BalanceSheetLineKind.Account, First, "Home Loan Offset", 872_416.32m)],
            sheet.LiabilityLines);
    }

    [Fact]
    public void Asset_lines_carry_the_asset_id_liability_lines_the_account_id_and_savings_none()
    {
        var sheet = Assert.Single(Calculate(
            [Account(First, "Loan"), Account(Second, "Bills")],
            [Balance(First, 4, 30, -50m), Balance(Second, 4, 30, 20m)],
            assets: [Asset(House, "Property")],
            valuations: [Valuation(House, 4, 30, 900m)]));

        Assert.Equal(
            [House, null],
            sheet.AssetLines.Select(line => line.Id));
        Assert.Equal(
            [BalanceSheetLineKind.Asset, BalanceSheetLineKind.Savings],
            sheet.AssetLines.Select(line => line.Kind));
        Assert.Equal([First], sheet.LiabilityLines.Select(line => line.Id));
    }

    [Fact]
    public void Savings_sorts_before_an_equal_line_with_the_same_name_by_its_empty_id()
    {
        var sheet = Assert.Single(Calculate(
            [Account(First)],
            [Balance(First, 4, 30, 100m)],
            assets: [Asset(House, "Savings")],
            valuations: [Valuation(House, 4, 30, 100m)]));

        Assert.Equal([null, House], sheet.AssetLines.Select(line => line.Id));
    }

    [Fact]
    public void A_positive_account_is_counted_in_the_savings_line()
    {
        var sheet = Assert.Single(Calculate(
            [Account(First), Account(Second, "Bills")],
            [Balance(First, 4, 30, 1_000m), Balance(Second, 4, 30, 250.50m)]));

        Assert.Equal(
            [new BalanceSheetLine(BalanceSheetLineKind.Savings, null, "Savings", 1_250.50m)],
            sheet.AssetLines);
        Assert.Empty(sheet.LiabilityLines);
    }

    [Fact]
    public void An_asset_valued_at_zero_is_listed_and_one_with_no_valuation_by_the_month_end_is_not()
    {
        var sheet = Assert.Single(Calculate(
            [Account(First)],
            [Balance(First, 4, 30, 10m)],
            assets: [Asset(House, "Property"), Asset(Super, "Superannuation"), Asset(Shares, "Shares")],
            valuations:
            [
                Valuation(House, 4, 30, 0m),
                Valuation(Super, 3, 1, 500m),
                Valuation(Super, 4, 30, 700m),
                Valuation(Shares, 5, 1, 900m),
            ]));

        Assert.Equal(["Superannuation", "Savings", "Property"], sheet.AssetLines.Select(line => line.Name));
        Assert.Equal(0m, sheet.AssetLines.Single(line => line.Name == "Property").Amount);
        Assert.Equal(700m, sheet.AssetLines.Single(line => line.Name == "Superannuation").Amount);
    }

    [Fact]
    public void Lines_are_largest_first_with_ties_by_name_then_id()
    {
        var sheet = Assert.Single(Calculate(
            [Account(Third, "Card B"), Account(First, "Card A"), Account(Second, "Card A")],
            [Balance(First, 4, 30, -100m), Balance(Second, 4, 30, -100m), Balance(Third, 4, 30, -300m)]));

        Assert.Equal(["Card B", "Card A", "Card A"], sheet.LiabilityLines.Select(line => line.Name));
        Assert.Equal([Third, First, Second], sheet.LiabilityLines.Select(line => line.Id));
        Assert.Equal([300m, 100m, 100m], sheet.LiabilityLines.Select(line => line.Amount));
    }

    [Fact]
    public void Lines_add_up_to_the_totals_to_the_cent()
    {
        var sheet = Assert.Single(Calculate(
            [Account(First), Account(Second, "Card"), Account(Third, "Loan")],
            [Balance(First, 4, 30, 1_234.56m), Balance(Second, 4, 30, -0.07m), Balance(Third, 4, 30, -999.99m)],
            [Available(Third, 4, 30, 100.01m)],
            [Asset(House, "Property")],
            [Valuation(House, 4, 29, 100_000.10m)]));

        Assert.Equal(sheet.Latest.TotalAssets, sheet.AssetLines.Sum(line => line.Amount));
        Assert.Equal(sheet.Latest.TotalLiabilities, sheet.LiabilityLines.Sum(line => line.Amount));
    }

    [Fact]
    public void Currencies_are_kept_apart_and_ordered_by_code()
    {
        var sheets = Calculate(
            [Account(First, "Local", "USD"), Account(Second, "Home", "AUD")],
            [Balance(First, 4, 30, 40m), Balance(Second, 4, 30, -25m)]);

        Assert.Equal(["AUD", "USD"], sheets.Select(sheet => sheet.CurrencyCode));
        Assert.Equal(25m, Assert.Single(sheets[0].LiabilityLines).Amount);
        Assert.Equal(40m, Assert.Single(sheets[1].AssetLines).Amount);
        Assert.Empty(sheets[1].LiabilityLines);
    }

    [Fact]
    public void Latest_and_prior_equal_the_net_position_for_the_same_inputs()
    {
        BalanceSheetAccount[] accounts = [Account(First), Account(Second, "Loan"), Account(Third, "Yen", "JPY")];
        CashBalance[] balances =
        [
            Balance(First, 3, 31, 800m), Balance(First, 4, 30, 900m),
            Balance(Second, 3, 31, -600.25m), Balance(Second, 4, 30, -613.10m),
            Balance(Third, 4, 30, 5000m),
        ];
        CashAvailable[] available = [Available(Second, 4, 30, 100m)];
        BalanceSheetAsset[] assets = [Asset(House, "Property")];
        NetPositionValuation[] valuations = [Valuation(House, 3, 1, 10_000m), Valuation(House, 4, 15, 11_000m)];

        var sheets = BalanceSheet.Calculate(accounts, balances, available, assets, valuations, AsOf);
        var cards = NetPosition.Calculate(
            accounts.Select(account => new CashAccount(account.Id, account.CurrencyCode)).ToList(),
            balances,
            available,
            assets.Select(asset => new NetPositionAsset(asset.Id, asset.CurrencyCode)).ToList(),
            valuations,
            AsOf);

        Assert.Equal(cards.Select(card => card.CurrencyCode), sheets.Select(sheet => sheet.CurrencyCode));
        Assert.Equal(cards.Select(card => card.Latest), sheets.Select(sheet => sheet.Latest));
        Assert.Equal(cards.Select(card => card.Prior), sheets.Select(sheet => sheet.Prior));
    }

    [Fact]
    public void Prior_is_null_when_there_is_no_data_by_the_prior_month_end()
    {
        var sheet = Assert.Single(Calculate([Account(First)], [Balance(First, 4, 10, 70m)]));

        Assert.Null(sheet.Prior);
        Assert.Equal(70m, sheet.Latest.TotalAssets);
    }

    [Theory]
    [InlineData(-1_000, 400, "Liability", 600)]
    [InlineData(-1_000, 1_500, "Asset", 500)]
    [InlineData(-1_000, null, "Liability", 1_000)]
    [InlineData(1_000, 400, "Asset", 1_000)]
    public void A_negative_balance_is_offset_by_its_available_amount(
        int balance,
        int? available,
        string side,
        int amount)
    {
        var sheet = Assert.Single(Calculate(
            [Account(First, "Offset")],
            [Balance(First, 4, 30, balance)],
            available is { } value ? [Available(First, 4, 30, value)] : []));

        if (side == "Liability")
        {
            Assert.Equal([new BalanceSheetLine(BalanceSheetLineKind.Account, First, "Offset", amount)], sheet.LiabilityLines);
            Assert.Equal(amount, sheet.Latest.TotalLiabilities);
            Assert.Equal(0m, sheet.Latest.TotalAssets);
        }
        else
        {
            Assert.Empty(sheet.LiabilityLines);
            Assert.Equal([new BalanceSheetLine(BalanceSheetLineKind.Savings, null, "Savings", amount)], sheet.AssetLines);
            Assert.Equal(amount, sheet.Latest.TotalAssets);
        }
    }

    [Fact]
    public void An_available_amount_is_not_added_to_a_positive_balance()
    {
        var sheet = Assert.Single(Calculate(
            [Account(First)], [Balance(First, 4, 30, 250m)], [Available(First, 4, 30, 9_999m)]));

        Assert.Equal(250m, Assert.Single(sheet.AssetLines).Amount);
    }

    [Fact]
    public void An_available_amount_after_the_month_end_is_ignored()
    {
        var sheet = Assert.Single(Calculate(
            [Account(First, "Offset")], [Balance(First, 4, 30, -100m)], [Available(First, 5, 2, 60m)]));

        Assert.Equal(100m, Assert.Single(sheet.LiabilityLines).Amount);
    }

    [Fact]
    public void The_trend_has_thirteen_months_oldest_first_ending_at_latest()
    {
        var sheet = Assert.Single(Calculate(
            [Account(First)],
            [
                new CashBalance(First, new DateOnly(2025, 4, 30), 1, 100m),
                new CashBalance(First, new DateOnly(2025, 8, 15), 1, 250m),
                Balance(First, 4, 30, 900m),
            ]));

        Assert.Equal(13, sheet.Trend.Count);
        // Apr 2025 is the oldest month, 12 before the latest month, Apr 2026.
        Assert.Equal(100m, sheet.Trend[0]!.Net);
        Assert.Equal(new DateOnly(2025, 4, 1), sheet.Trend[0]!.Month);
        Assert.Equal(250m, sheet.Trend[4]!.Net);
        Assert.Equal(250m, sheet.Trend[11]!.Net);
        Assert.Equal(sheet.Latest, sheet.Trend[12]);
    }

    [Fact]
    public void The_trend_reaches_back_to_the_first_data_when_that_is_more_than_a_year_ago()
    {
        var sheet = Assert.Single(Calculate(
            [Account(First)],
            [
                new CashBalance(First, new DateOnly(2024, 1, 10), 1, 100m),
                Balance(First, 4, 30, 900m),
            ]));

        // Jan 2024 to Apr 2026 is 28 months.
        Assert.Equal(28, sheet.Trend.Count);
        Assert.Equal(100m, sheet.Trend[0]!.Net);
        Assert.Equal(new DateOnly(2024, 1, 1), sheet.Trend[0]!.Month);
        Assert.Equal(sheet.Latest, sheet.Trend[^1]);
    }

    [Fact]
    public void A_trend_month_before_the_first_data_is_null()
    {
        var sheet = Assert.Single(Calculate([Account(First)], [Balance(First, 1, 20, 40m)]));

        Assert.All(sheet.Trend.Take(9), month => Assert.Null(month));
        Assert.Equal(40m, sheet.Trend[9]!.Net);
        Assert.Equal(new DateOnly(2026, 1, 1), sheet.Trend[9]!.Month);
    }

    [Fact]
    public void Each_trend_month_carries_its_three_totals_and_the_latest_equals_the_boxes()
    {
        var sheet = Assert.Single(Calculate(
            [Account(First, "Loan"), Account(Second, "Everyday")],
            [Balance(First, 3, 31, -500m), Balance(Second, 3, 31, 40m), Balance(First, 4, 30, -700m), Balance(Second, 4, 30, 90m)],
            assets: [Asset(House, "Property")],
            valuations: [Valuation(House, 3, 15, 1_000m), Valuation(House, 4, 30, 1_100m)]));

        Assert.Equal(1_040m, sheet.Trend[11]!.TotalAssets);
        Assert.Equal(500m, sheet.Trend[11]!.TotalLiabilities);
        Assert.Equal(540m, sheet.Trend[11]!.Net);
        Assert.Equal(sheet.Prior, sheet.Trend[11]);
        Assert.Equal(sheet.Latest, sheet.Trend[12]);
        Assert.All(
            sheet.Trend.OfType<MonthEndNetPosition>(),
            month => Assert.Equal(month.Net, month.TotalAssets - month.TotalLiabilities));
    }

    [Fact]
    public void A_trend_month_with_no_liabilities_has_zero_liabilities_not_null()
    {
        var sheet = Assert.Single(Calculate([Account(First)], [Balance(First, 1, 20, 40m)]));

        Assert.All(sheet.Trend.Take(9), month => Assert.Null(month));
        Assert.Equal(0m, sheet.Trend[9]!.TotalLiabilities);
        Assert.Equal(40m, sheet.Trend[9]!.TotalAssets);
    }

    [Fact]
    public void With_no_data_one_empty_sheet_in_aud_is_returned()
    {
        var sheet = Assert.Single(Calculate());

        Assert.Equal("AUD", sheet.CurrencyCode);
        Assert.Equal(new DateOnly(2026, 4, 1), sheet.Latest.Month);
        Assert.Equal(0m, sheet.Latest.TotalAssets);
        Assert.Equal(0m, sheet.Latest.TotalLiabilities);
        Assert.Null(sheet.Prior);
        Assert.Empty(sheet.AssetLines);
        Assert.Empty(sheet.LiabilityLines);
    }
}

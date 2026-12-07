using Clutch.API.Domain.Dashboard;
using Clutch.API.Domain.Transactions;

namespace Clutch.API.Tests.Unit.Dashboard;

public sealed class AssetNetPositionTests
{
    private static readonly Guid AssetId = Guid.Parse("00000000-0000-0000-0000-0000000000a1");
    private static readonly Guid OtherAssetId = Guid.Parse("00000000-0000-0000-0000-0000000000a2");
    private static readonly Guid Rent = Guid.Parse("00000000-0000-0000-0000-000000000001");
    private static readonly Guid Bills = Guid.Parse("00000000-0000-0000-0000-000000000002");
    private static readonly Guid Spare = Guid.Parse("00000000-0000-0000-0000-000000000003");

    // The newest month counted is November 2026.
    private static readonly DateOnly AsOf = new(2026, 12, 7);

    private static NetPositionLinkedAccount Income(Guid id, string currency = "AUD", params string[] descriptions) =>
        new(id, currency, descriptions.Length == 0 ? ["Rent"] : descriptions);

    private static NetPositionLinkedAccount Expense(Guid id, string currency = "AUD", params string[] descriptions) =>
        new(id, currency, descriptions);

    private static NetPositionAssetRules Asset(
        NetPositionLinkedAccount[]? income = null,
        NetPositionLinkedAccount[]? expense = null,
        string name = "Rental Unit",
        string currency = "AUD",
        Guid? id = null) =>
        new(id ?? AssetId, name, currency, income ?? [Income(Rent)], expense ?? [Expense(Bills)]);

    private static NetPositionTransaction Tx(
        Guid account,
        int month,
        decimal amount,
        TransactionDirection direction,
        string description = "Rent",
        int day = 5,
        int year = 2026) =>
        new(account, new DateOnly(year, month, day), description, amount, direction);

    private static IReadOnlyList<AssetNetPositionCard> Calculate(
        NetPositionAssetRules[] assets,
        NetPositionTransaction[]? transactions = null,
        NetPositionValuation[]? valuations = null) =>
        AssetNetPosition.Calculate(assets, transactions ?? [], valuations ?? [], AsOf);

    private static AssetNetPositionCard Single(
        NetPositionAssetRules asset,
        params NetPositionTransaction[] transactions) =>
        Assert.Single(Calculate([asset], transactions));

    [Fact]
    public void Positions_accumulate_month_by_month()
    {
        var card = Single(
            Asset(),
            Tx(Bills, 10, 500, TransactionDirection.Incoming, "Plumber"),
            Tx(Bills, 11, 500, TransactionDirection.Incoming, "Plumber"));

        Assert.Equal([-500m, -1000m], card.Months.Select(month => month.Position));
        Assert.Equal([new DateOnly(2026, 10, 1), new DateOnly(2026, 11, 1)], card.Months.Select(month => month.Month));
    }

    [Fact]
    public void A_month_with_income_and_expense_reports_both_and_moves_the_position()
    {
        var card = Single(
            Asset(),
            Tx(Bills, 10, 500, TransactionDirection.Incoming),
            Tx(Rent, 11, 2000, TransactionDirection.Incoming),
            Tx(Bills, 11, 800, TransactionDirection.Incoming));

        var november = card.Months[1];
        Assert.Equal(700m, november.Position);
        Assert.Equal(2000m, november.Income);
        Assert.Equal(800m, november.Expense);
    }

    [Fact]
    public void A_month_with_nothing_carries_the_position_and_shows_zeros()
    {
        var card = Single(
            Asset(),
            Tx(Bills, 8, 300, TransactionDirection.Incoming),
            Tx(Bills, 11, 100, TransactionDirection.Incoming));

        Assert.Equal(
            [new DateOnly(2026, 8, 1), new DateOnly(2026, 9, 1), new DateOnly(2026, 10, 1), new DateOnly(2026, 11, 1)],
            card.Months.Select(month => month.Month));
        var september = card.Months[1];
        Assert.Equal(-300m, september.Position);
        Assert.Equal(0m, september.Income);
        Assert.Equal(0m, september.Expense);
    }

    [Theory]
    [InlineData(true, TransactionDirection.Incoming, 100, 0)]
    [InlineData(true, TransactionDirection.Outgoing, 0, 0)]
    [InlineData(false, TransactionDirection.Incoming, 0, 100)]
    [InlineData(false, TransactionDirection.Outgoing, 0, 0)]
    public void Without_expense_descriptions_a_loan_account_counts_payments_in_as_expense(
        bool incomeAccount,
        TransactionDirection direction,
        int income,
        int expense)
    {
        // Income counts deposits only; an expense account with no descriptions is a loan account.
        var card = Assert.Single(Calculate(
            [Asset()],
            [Tx(incomeAccount ? Rent : Bills, 11, 100, direction)]));

        // A withdrawal on an income account counts nothing, so no month is charted.
        var month = card.Months.SingleOrDefault();
        Assert.Equal(income, month?.Income ?? 0);
        Assert.Equal(expense, month?.Expense ?? 0);
    }

    [Fact]
    public void A_loan_account_counts_only_its_incoming_transactions_as_expense()
    {
        var card = Single(
            Asset(),
            Tx(Bills, 11, 264.42m, TransactionDirection.Incoming, "DISBURSAL FROM ACCOUNT"),
            Tx(Bills, 11, 213393.27m, TransactionDirection.Incoming, "DISBURSAL FROM ACCOUNT"),
            Tx(Bills, 11, 280000m, TransactionDirection.Outgoing, "LOAN DISBURSAL"),
            Tx(Bills, 11, 14.42m, TransactionDirection.Outgoing, "DLI DIRECT LINK TITLE SEARCH"));

        var month = Assert.Single(card.Months);
        Assert.Equal(213657.69m, month.Expense);
        Assert.Equal(-213657.69m, month.Position);
    }

    [Fact]
    public void Debt_is_the_negative_latest_balance_of_expense_accounts_without_descriptions()
    {
        var card = Assert.Single(AssetNetPosition.Calculate(
            [Asset(expense: [Expense(Bills), Expense(Spare), Expense(Bills, "AUD", "Plumber")])],
            [],
            [],
            AsOf,
            [
                new CashBalance(Bills, new DateOnly(2026, 11, 3), 1, -50m),
                new CashBalance(Bills, new DateOnly(2026, 11, 3), 2, -80m),
                new CashBalance(Bills, new DateOnly(2026, 12, 8), 1, -999m),
                new CashBalance(Spare, new DateOnly(2026, 11, 1), 1, 25m),
            ]));

        Assert.Equal(-80m, card.Debt);
    }

    [Fact]
    public void Debt_is_zero_without_a_balance()
    {
        var card = Assert.Single(AssetNetPosition.Calculate([Asset()], [], [], AsOf));

        Assert.Equal(0m, card.Debt);
    }

    [Fact]
    public void With_descriptions_income_counts_deposits_and_expense_counts_withdrawals_only()
    {
        var asset = Asset(
            income: [Income(Rent, "AUD", "Rent")],
            expense: [Expense(Bills, "AUD", "Plumber")]);

        var card = Single(
            asset,
            Tx(Rent, 11, 2000, TransactionDirection.Incoming, "Rent"),
            Tx(Rent, 11, 50, TransactionDirection.Outgoing, "Rent refund"),
            Tx(Bills, 11, 300, TransactionDirection.Outgoing, "Plumber"),
            Tx(Bills, 11, 70, TransactionDirection.Incoming, "Plumber refund"));

        var month = Assert.Single(card.Months);
        Assert.Equal(2000m, month.Income);
        Assert.Equal(300m, month.Expense);
        Assert.Equal(1700m, month.Position);
    }

    [Fact]
    public void An_expense_account_without_descriptions_counts_every_transaction()
    {
        var card = Single(
            Asset(),
            Tx(Bills, 11, 10, TransactionDirection.Incoming, "Anything"),
            Tx(Bills, 11, 20, TransactionDirection.Incoming, "Else"));

        Assert.Equal(30m, card.Months[0].Expense);
    }

    [Fact]
    public void Descriptions_match_ignoring_case_and_as_a_part_of_the_text()
    {
        var asset = Asset(
            income: [Income(Rent, "AUD", "rent")],
            expense: [Expense(Bills, "AUD", "plumb")]);

        var card = Single(
            asset,
            Tx(Rent, 11, 100, TransactionDirection.Incoming, "Weekly RENT payment"),
            Tx(Rent, 11, 7, TransactionDirection.Incoming, "Bond"),
            Tx(Bills, 11, 40, TransactionDirection.Outgoing, "The Plumber"),
            Tx(Bills, 11, 9, TransactionDirection.Outgoing, "Electricity"));

        var month = Assert.Single(card.Months);
        Assert.Equal(100m, month.Income);
        Assert.Equal(40m, month.Expense);
    }

    [Fact]
    public void The_month_of_as_of_and_later_are_not_counted()
    {
        var card = Single(
            Asset(),
            Tx(Bills, 11, 10, TransactionDirection.Incoming),
            Tx(Bills, 12, 99, TransactionDirection.Incoming, day: 1),
            Tx(Bills, 1, 99, TransactionDirection.Incoming, year: 2027));

        var month = Assert.Single(card.Months);
        Assert.Equal(new DateOnly(2026, 11, 1), month.Month);
    }

    [Fact]
    public void An_asset_with_no_matching_transaction_has_an_empty_chart()
    {
        var card = Single(Asset(), Tx(Rent, 11, 5, TransactionDirection.Incoming, "Bond"));

        Assert.Empty(card.Months);
    }

    [Fact]
    public void Other_currency_accounts_and_their_transactions_never_count()
    {
        var asset = Asset(
            income: [Income(Rent), Income(Spare, "USD")],
            expense: [Expense(Bills)]);

        var card = Single(
            asset,
            Tx(Rent, 11, 100, TransactionDirection.Incoming),
            Tx(Spare, 11, 5000, TransactionDirection.Incoming));

        Assert.Equal(100m, card.Months[0].Income);
    }

    [Theory]
    [MemberData(nameof(NonQualifying))]
    public void An_asset_not_fully_configured_gets_no_card(NetPositionAssetRules asset) =>
        Assert.Empty(Calculate([asset], [Tx(Rent, 11, 1, TransactionDirection.Incoming)]));

    public static TheoryData<NetPositionAssetRules> NonQualifying => new()
    {
        Asset(income: [], expense: [Expense(Bills)]),
        Asset(income: [Income(Rent)], expense: []),
        Asset(income: [], expense: []),
        Asset(income: [new NetPositionLinkedAccount(Rent, "AUD", [])]),
        Asset(income: [Income(Rent)], expense: [Expense(Rent)]),
        Asset(income: [Income(Rent)], expense: [Expense(Bills, "USD")]),
        Asset(income: [Income(Rent, "USD")], expense: [Expense(Bills)]),
    };

    [Fact]
    public void An_account_on_both_sides_splits_by_description_and_never_counts_a_transaction_twice()
    {
        var asset = Asset(
            income: [Income(Rent, "AUD", "Rent payment")],
            expense: [Expense(Rent, "AUD", "Gympie", "Rent")]);

        var card = Single(
            asset,
            Tx(Rent, 11, 2000, TransactionDirection.Incoming, "Cienna Rent payment"),
            Tx(Rent, 11, 300, TransactionDirection.Outgoing, "Gympie rates"),
            Tx(Rent, 11, 40, TransactionDirection.Outgoing, "Unrelated"));

        var month = Assert.Single(card.Months);
        Assert.Equal(2000m, month.Income);
        Assert.Equal(300m, month.Expense);
        Assert.Equal(1700m, month.Position);
    }

    [Fact]
    public void Qualifying_assets_are_ordered_by_name_and_an_account_may_serve_two_assets()
    {
        var cards = Calculate(
        [
            Asset(name: "van", id: AssetId),
            Asset(name: "Apartment", id: OtherAssetId),
        ]);

        Assert.Equal(["Apartment", "van"], cards.Select(card => card.Name));
    }

    [Fact]
    public void The_latest_valuation_is_the_latest_date_whatever_the_order()
    {
        var card = Assert.Single(Calculate(
            [Asset()],
            valuations:
            [
                new NetPositionValuation(AssetId, new DateOnly(2026, 9, 1), 420_000m),
                new NetPositionValuation(AssetId, new DateOnly(2026, 6, 1), 400_000m),
                new NetPositionValuation(OtherAssetId, new DateOnly(2026, 10, 1), 1m),
            ]));

        Assert.Equal(new AssetLatestValuation(420_000m, new DateOnly(2026, 9, 1)), card.LatestValuation);
    }

    [Fact]
    public void An_asset_without_a_valuation_has_none() =>
        Assert.Null(Assert.Single(Calculate([Asset()])).LatestValuation);
}

using Clutch.API.Domain.Assets;
using Clutch.API.Domain.Shared;

namespace Clutch.API.Tests.Unit.Assets;

// 057 T046: a changed expense list replaces its rows; an equal one keeps them.
public sealed class AssetTests
{
    private static readonly Guid Fuel = Guid.NewGuid();
    private static readonly Guid Rates = Guid.NewGuid();

    [Fact]
    public void Equal_expense_accounts_and_descriptions_keep_the_stored_rows()
    {
        var asset = WithExpenses(Expense(Fuel, "Fuel", "Tolls"), Expense(Rates));
        var rows = RowIds(asset);

        asset.SetCashFlowRules(Rules(Expense(Fuel, "Fuel", "Tolls"), Expense(Rates)));

        Assert.Equal(rows, RowIds(asset));
    }

    public static TheoryData<string[]> ChangedDescriptions => new()
    {
        { ["Tolls", "Fuel"] },
        { ["Fuel", "tolls"] },
        { ["Fuel"] },
        { ["Fuel", "Tolls", "Parking"] },
    };

    [Theory]
    [MemberData(nameof(ChangedDescriptions))]
    public void Changed_expense_descriptions_replace_the_rows(string[] descriptions)
    {
        var asset = WithExpenses(Expense(Fuel, "Fuel", "Tolls"), Expense(Rates));
        var rows = RowIds(asset);

        asset.SetCashFlowRules(Rules(Expense(Fuel, descriptions), Expense(Rates)));

        Assert.Empty(RowIds(asset).Intersect(rows));
        var stored = asset.OrderedExpenseAccounts();
        Assert.Equal([Fuel, Rates], stored.Select(entry => entry.AccountId));
        Assert.Equal(descriptions, stored[0].OrderedDescriptions());
        Assert.Empty(stored[1].OrderedDescriptions());
    }

    [Fact]
    public void Changing_only_expense_descriptions_keeps_the_income_rows()
    {
        var income = new ValidIncomeAccount(Rates, ["Rent"]);
        var asset = Create();
        asset.SetCashFlowRules(new ValidCashFlowRules([income], [Expense(Fuel, "Fuel")]));
        var incomeRow = Assert.Single(asset.IncomeAccounts).Id;

        asset.SetCashFlowRules(new ValidCashFlowRules([income], [Expense(Fuel, "Tolls")]));

        Assert.Equal(incomeRow, Assert.Single(asset.IncomeAccounts).Id);
        Assert.Equal(["Tolls"], Assert.Single(asset.ExpenseAccounts).OrderedDescriptions());
    }

    private static ValidExpenseAccount Expense(Guid accountId, params string[] descriptions) =>
        new(accountId, descriptions);

    private static ValidCashFlowRules Rules(params ValidExpenseAccount[] expenses) => new([], expenses);

    private static Asset WithExpenses(params ValidExpenseAccount[] expenses)
    {
        var asset = Create();
        asset.SetCashFlowRules(Rules(expenses));
        return asset;
    }

    private static Asset Create()
    {
        Assert.True(Currency.TryGet("AUD", out var currency));
        return Asset.Create(
            "user-1",
            new ValidAsset("House", null, currency!, [new ValidValuation(null, 100m, new DateOnly(2026, 1, 1))]),
            new DateTimeOffset(2026, 12, 6, 0, 0, 0, TimeSpan.Zero));
    }

    // The entry rows and their description rows: replacement gives every one a new id.
    private static List<Guid> RowIds(Asset asset) =>
        asset.ExpenseAccounts
            .SelectMany(entry => entry.Descriptions.Select(description => description.Id).Prepend(entry.Id))
            .ToList();
}

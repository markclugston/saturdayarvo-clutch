using Clutch.API.Domain.Transactions;
using Clutch.API.Tests.Integration.Accounts;
using static Clutch.API.Tests.Integration.Budget.BudgetTestSupport;

namespace Clutch.API.Tests.Integration.Categorisation;

[Collection(SqlServerCollection.Name)]
public sealed class ConfidenceStorageTests(SqlServerFixture fixture)
{
    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task Automatic_allocations_store_and_show_their_confidence_and_manual_ones_show_none()
    {
        using var user = await EngineUser.CreateAsync(fixture);
        var history = await MlHistory.SeedAsync(user);
        var date = new DateOnly(2026, 11, 10);
        var exactSource = await user.SeedRowAsync("Amber Fitness", history.Gym, amount: 20m, date: date);
        var exactRow = await user.SeedRowAsync("Amber Fitness", amount: 20m, date: date);
        var mlRow = await user.SeedRowAsync("Zephyr Fitness", amount: 20m, date: date);
        await history.TriggerAsync(user);
        await user.SettleAsync();

        await user.AssertAutomaticAsync(exactRow, history.Gym, AutomaticStage.Exact);
        await user.AssertAutomaticAsync(mlRow, history.Gym, AutomaticStage.Ml);
        Assert.Equal(1m, (await user.RowAsync(exactRow)).AutomaticConfidence);
        var ml = (await user.RowAsync(mlRow)).AutomaticConfidence;
        Assert.InRange(ml!.Value, 0.0001m, 1m);
        Assert.Null((await user.RowAsync(exactSource)).AutomaticConfidence);

        var items = await TransactionsAsync(user.Client, "2026-11", history.Gym.ToString());
        var exact = items.Single(item => item.Id == exactRow);
        Assert.Equal("Automatic", exact.Allocation);
        Assert.Equal(100, exact.ConfidencePercent);
        var model = items.Single(item => item.Id == mlRow);
        // 078 FR-013: the stored probability, rounded down, with no ceiling.
        Assert.Equal((int)Math.Floor(ml.Value * 100m), model.ConfidencePercent);
        var manual = items.Single(item => item.Id == exactSource);
        Assert.Equal("Manual", manual.Allocation);
        Assert.Null(manual.ConfidencePercent);
    }
}

using Clutch.API.Domain.Transactions;
using Clutch.API.Infrastructure.Categorisation;
using Clutch.API.Tests.Integration.Accounts;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Clutch.API.Tests.Integration.Categorisation;

[Collection(SqlServerCollection.Name)]
public sealed class AgeRuleTests(SqlServerFixture fixture)
{
    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task A_key_whose_conflicting_signal_passed_13_months_becomes_certain_without_user_action()
    {
        using var user = await EngineUser.CreateAsync(fixture);
        var fun = await user.CategoryAsync("Fun");
        var garden = await user.CategoryAsync("Garden");
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        await user.SeedRowAsync("Kiosk Zed", fun, date: today.AddMonths(-13).AddDays(-3));
        await user.SeedRowAsync("Kiosk Zed", garden, date: today.AddMonths(-1));
        var unrelated = await user.SeedRowAsync("Something Else");
        await user.AllocateRowsAsync(garden, unrelated);
        await user.SettleAsync();
        var target = await user.SeedRowAsync("Kiosk Zed");
        DateOnly? earlier = today.AddDays(-10);
        await user.QueryAsync(db => db.CategorisationStates
            .Where(state => state.OwnerUserId == user.UserId)
            .ExecuteUpdateAsync(setters => setters.SetProperty(state => state.AgeRuleCheckedOn, earlier)));
        // The check takes users a page at a time in owner order; the shared database holds many others.
        DateOnly? checkedToday = today;
        await user.QueryAsync(db => db.CategorisationStates
            .Where(state => state.OwnerUserId != user.UserId)
            .ExecuteUpdateAsync(setters => setters.SetProperty(state => state.AgeRuleCheckedOn, checkedToday)));
        var worker = ActivatorUtilities.CreateInstance<CategorisationWorker>(user.Factory.Services);

        await worker.AgeRuleCheckOnceAsync(CancellationToken.None);

        var deadline = DateTime.UtcNow.AddSeconds(30);
        while ((await user.RowAsync(target)).CategoryNodeId is null && DateTime.UtcNow < deadline)
        {
            await Task.Delay(200);
        }

        await user.AssertAutomaticAsync(target, garden, AutomaticStage.Exact);
        Assert.Equal(today, (await user.StateAsync()).AgeRuleCheckedOn);
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task A_second_check_on_the_same_day_records_nothing()
    {
        using var user = await EngineUser.CreateAsync(fixture);
        var garden = await user.CategoryAsync("Garden");
        var unrelated = await user.SeedRowAsync("Something Else");
        await user.AllocateRowsAsync(garden, unrelated);
        await user.SettleAsync();
        DateOnly? checkedToday = DateOnly.FromDateTime(DateTime.UtcNow);
        await user.QueryAsync(db => db.CategorisationStates
            .Where(state => state.OwnerUserId != user.UserId)
            .ExecuteUpdateAsync(setters => setters.SetProperty(state => state.AgeRuleCheckedOn, checkedToday)));
        var worker = ActivatorUtilities.CreateInstance<CategorisationWorker>(user.Factory.Services);
        await worker.AgeRuleCheckOnceAsync(CancellationToken.None);
        await user.DrainAsync();
        var before = (await user.StateAsync()).AgeRuleCheckedOn;

        await worker.AgeRuleCheckOnceAsync(CancellationToken.None);

        Assert.Equal(before, (await user.StateAsync()).AgeRuleCheckedOn);
        Assert.Empty(await user.WorkItemsAsync());
    }
}

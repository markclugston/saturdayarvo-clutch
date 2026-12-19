using Clutch.API.Domain.Categorisation;
using Clutch.API.Domain.Transactions;
using Clutch.API.Infrastructure.Categorisation;
using Clutch.API.Tests.Integration.Accounts;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Clutch.API.Tests.Integration.Categorisation;

/// <summary>What the 075 migration leaves for the engine to settle after release (FR-030, SC-005).</summary>
[Collection(SqlServerCollection.Name)]
public sealed class ReleaseTests(SqlServerFixture fixture)
{
    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task After_the_migration_uncertain_matches_are_decided_again_and_model_rows_are_scored_with_confidence()
    {
        using var user = await EngineUser.CreateAsync(fixture);
        var history = await MlHistory.SeedAsync(user);
        var modelRow = await user.SeedRowAsync("Zephyr Fitness");
        await history.TriggerAsync(user);
        await user.SettleAsync();
        await user.AssertAutomaticAsync(modelRow, history.Gym, AutomaticStage.Ml);

        // A key the 074 rules decided automatically though its decisions disagree.
        await user.SeedRowAsync("Dual Name", history.Gym);
        await user.SeedRowAsync("Dual Name", history.Fuel);
        var dual = await user.SeedRowAsync("Dual Name");
        var manual = history.Last;
        var stage = (AutomaticStage?)AutomaticStage.Exact;
        var source = (AllocationSource?)AllocationSource.Automatic;
        Guid? gym = history.Gym;
        decimal? none = null;
        await user.QueryAsync(async db =>
        {
            await db.Transactions.Where(row => row.Id == dual).ExecuteUpdateAsync(setters => setters
                .SetProperty(row => row.CategoryNodeId, gym)
                .SetProperty(row => row.AllocationSource, source)
                .SetProperty(row => row.AutomaticStage, stage)
                .SetProperty(row => row.AutomaticConfidence, (decimal?)1m));
            // As the release found it: no confidence stored on the model's allocation.
            return await db.Transactions.Where(row => row.Id == modelRow).ExecuteUpdateAsync(setters => setters
                .SetProperty(row => row.AutomaticConfidence, none));
        });
        var manualBefore = await user.RowAsync(manual);

        // The migration's own statements: an All item for every user, and scoring pending.
        await user.QueryAsync(async db =>
        {
            db.CategorisationWorkItems.Add(CategorisationWorkItem.ForAll(user.UserId, DateTimeOffset.UtcNow));
            await db.SaveChangesAsync();
            return await db.CategorisationStates.Where(state => state.OwnerUserId == user.UserId)
                .ExecuteUpdateAsync(setters => setters.SetProperty(state => state.ScoringPending, true));
        });
        await user.SettleAsync();

        var decided = await user.RowAsync(dual);
        Assert.NotEqual(AutomaticStage.Exact, decided.AutomaticStage);
        var scored = await user.RowAsync(modelRow);
        Assert.Equal(AutomaticStage.Ml, scored.AutomaticStage);
        Assert.NotNull(scored.AutomaticConfidence);
        var manualAfter = await user.RowAsync(manual);
        Assert.Equal(manualBefore.CategoryNodeId, manualAfter.CategoryNodeId);
        Assert.Equal(AllocationSource.Manual, manualAfter.AllocationSource);
        Assert.False((await user.StateAsync()).ScoringPending);
    }

    // 078 US2, FR-006, FR-007, FR-014, SC-002: the rule version rise catches up existing transactions.
    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task The_new_rules_allocate_cut_spellings_and_restate_merchant_confidence()
    {
        using var user = await EngineUser.CreateAsync(fixture);
        var grooming = await user.CategoryAsync("Grooming");
        var gifts = await user.CategoryAsync("Gifts");
        var manual = await user.SeedRowAsync("SHRI DURGA ENTERPR ALTONA NORTH AUS", grooming);
        var other = await user.SeedRowAsync("ACME PRINTERS", gifts);
        var cut = await user.SeedRowAsync("SHRI DURGA ENTERPRIS ONA NORTH VIC AU");
        var merchant = await user.SeedRowAsync("SHRI DURGA ENTERPR NEWPORT AUS");
        var stage = (AutomaticStage?)AutomaticStage.Merchant;
        var source = (AllocationSource?)AllocationSource.Automatic;
        Guid? node = grooming;
        // As the previous rules left them: a merchant match at 100%, the cut spelling unallocated.
        await user.QueryAsync(async db =>
        {
            await db.Transactions.Where(row => row.Id == merchant).ExecuteUpdateAsync(setters => setters
                .SetProperty(row => row.CategoryNodeId, node)
                .SetProperty(row => row.AllocationSource, source)
                .SetProperty(row => row.AutomaticStage, stage)
                .SetProperty(row => row.AutomaticConfidence, (decimal?)1m));
            var ids = new[] { manual, other, cut, merchant };
            return await db.Transactions.Where(row => ids.Contains(row.Id))
                .ExecuteUpdateAsync(setters => setters.SetProperty(row => row.MerchantRulesVersion, 2));
        });
        var before = new[] { await user.RowAsync(manual), await user.RowAsync(other) };

        await user.Factory.Services.GetRequiredService<CategorisationBackfill>().RunAsync(CancellationToken.None);
        await user.SettleAsync();

        await user.AssertAutomaticAsync(cut, grooming, AutomaticStage.Merchant);
        Assert.Equal(0.90m, (await user.RowAsync(cut)).AutomaticConfidence);
        Assert.Equal(0.95m, (await user.RowAsync(merchant)).AutomaticConfidence);
        foreach (var row in before)
        {
            var after = await user.RowAsync(row.Id);
            Assert.Equal(
                (row.CategoryNodeId, row.AllocationSource, row.AllocationVersion),
                (after.CategoryNodeId, after.AllocationSource, after.AllocationVersion));
        }
    }
}

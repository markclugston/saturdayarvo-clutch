using Clutch.API.Application.Categorisation;
using Clutch.API.Domain.Categorisation;
using Clutch.API.Domain.Transactions;
using Clutch.API.Infrastructure.Categorisation;
using Clutch.API.Tests.Integration.Accounts;
using Microsoft.EntityFrameworkCore;
using static Clutch.API.Tests.Integration.Mortgages.MortgageTestSupport;

namespace Clutch.API.Tests.Integration.Categorisation;

[Collection(SqlServerCollection.Name)]
public sealed class MlStageTests(SqlServerFixture fixture)
{
    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task New_names_are_categorised_by_the_model_after_the_quiet_period()
    {
        using var user = await EngineUser.CreateAsync(fixture);
        var history = await MlHistory.SeedAsync(user);
        var gymRow = await user.SeedRowAsync("Zephyr Fitness");
        var fuelRow = await user.SeedRowAsync("Zephyr Fuel");
        var refund = await user.SeedRowAsync("Zephyr Fitness", direction: TransactionDirection.Incoming);
        await history.TriggerAsync(user);

        await user.DrainAsync();
        await user.AssertUnallocatedAsync(gymRow, fuelRow);

        await user.SettleAsync();

        await user.AssertAutomaticAsync(gymRow, history.Gym, AutomaticStage.Ml);
        await user.AssertAutomaticAsync(fuelRow, history.Fuel, AutomaticStage.Ml);
        await user.AssertUnallocatedAsync(refund);
        Assert.Contains(await user.AuditsAsync("TransactionAutoCategorise"),
            text => text.Contains("to Gym by ML model 1: confidence 0.", StringComparison.Ordinal)
                || text.Contains("to Gym by ML model 1: confidence 1.", StringComparison.Ordinal));
        var state = await user.StateAsync();
        Assert.Equal(state.SignalsRevision, state.MlSignalsRevision);
        Assert.False(state.ScoringPending);
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task Losing_the_decisions_withdraws_the_model_and_its_categorisations()
    {
        using var user = await EngineUser.CreateAsync(fixture);
        var history = await MlHistory.SeedAsync(user);
        var gymRow = await user.SeedRowAsync("Zephyr Fitness");
        await history.TriggerAsync(user);
        await user.SettleAsync();
        await user.AssertAutomaticAsync(gymRow, history.Gym, AutomaticStage.Ml);

        using var response = await SendAsync(
            user.Client, HttpMethod.Delete, $"/api/category-nodes/{history.Fuel}", null);
        Assert.True(response.IsSuccessStatusCode, $"{response.StatusCode}");
        await user.SettleAsync();

        await user.AssertUnallocatedAsync(gymRow);
        Assert.False(await user.QueryAsync(db =>
            db.CategorisationModels.AnyAsync(model => model.OwnerUserId == user.UserId)));
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task An_unusable_or_outdated_model_is_discarded_and_trained_again()
    {
        using var user = await EngineUser.CreateAsync(fixture);
        var history = await MlHistory.SeedAsync(user);
        await history.TriggerAsync(user);
        await user.SettleAsync();
        var stored = await Model();
        var models = user.QueryAsync(db => Task.FromResult(db.CategorisationModels));

        foreach (var (bytes, version) in new[] { (new byte[] { 1, 2, 3 }, stored.FormatVersion), (stored.Model, -1) })
        {
            await user.QueryAsync(db => db.CategorisationModels
                .Where(model => model.OwnerUserId == user.UserId)
                .ExecuteUpdateAsync(setters => setters
                    .SetProperty(model => model.Model, bytes)
                    .SetProperty(model => model.FormatVersion, version)));
            await user.QueryAsync(db => db.CategorisationStates
                .Where(state => state.OwnerUserId == user.UserId)
                .ExecuteUpdateAsync(setters => setters.SetProperty(state => state.ScoringPending, true)));
            var row = await user.SeedRowAsync("Zephyr Fitness");

            await user.DrainAsync();

            await user.AssertAutomaticAsync(row, history.Gym, AutomaticStage.Ml);
            var replaced = await Model();
            Assert.Equal(stored.FormatVersion, replaced.FormatVersion);
            Assert.True(replaced.Model.Length > 3);
        }

        Task<CategorisationModel> Model() => user.QueryAsync(db => db.CategorisationModels
            .AsNoTracking()
            .SingleAsync(model => model.OwnerUserId == user.UserId));
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task Four_allocations_without_a_pause_start_an_overdue_run()
    {
        using var user = await EngineUser.CreateAsync(fixture);
        var history = await MlHistory.SeedAsync(user);
        var gymRow = await user.SeedRowAsync("Zephyr Fitness");
        await history.TriggerAsync(user);
        for (var index = 0; index < 3; index++)
        {
            await user.AllocateRowsAsync(history.Gym, await user.SeedRowAsync($"Extra{index} Fitness"));
        }

        var result = await user.RunAsync();

        Assert.True(result!.WasOverdue);
        await user.AssertAutomaticAsync(gymRow, history.Gym, AutomaticStage.Ml);
        var state = await user.StateAsync();
        Assert.Equal(state.ManualActionsRevision, state.MlManualActionsRevision);
        Assert.NotNull(state.LastOverdueCompletedAtUtc);
        Assert.Null(state.RunId);
    }
}

/// <summary>Enough decisions, under names no other stage can match, to activate ML.</summary>
internal sealed record MlHistory(Guid Gym, Guid Fuel, Guid Last)
{
    private static readonly string[] Names =
    [
        "Amber", "Banksia", "Coral", "Dingo", "Ember", "Fern", "Galah", "Harbour", "Ivy", "Jarrah", "Koala",
        "Lorikeet", "Magpie", "Nectar", "Ochre", "Possum", "Quokka", "Rosella", "Saltbush", "Taipan", "Uluru",
        "Verdant", "Wattle", "Yabby", "Acacia", "Bilby", "Cedar", "Damper", "Echidna", "Figtree",
    ];

    public static async Task<MlHistory> SeedAsync(EngineUser user)
    {
        var gym = await user.CategoryAsync("Gym");
        var fuel = await user.CategoryAsync("Fuel");
        foreach (var name in Names)
        {
            await user.SeedRowAsync($"{name} Fitness", gym, amount: 20m);
            await user.SeedRowAsync($"{name} Fuel", fuel, amount: 90m);
        }

        return new MlHistory(gym, fuel, await user.SeedRowAsync("Mallee Fitness", amount: 20m));
    }

    // Seeded rows record no work; one allocation through the API starts the engine.
    public Task TriggerAsync(EngineUser user) => user.AllocateRowsAsync(Gym, Last);
}

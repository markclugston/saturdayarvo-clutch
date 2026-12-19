using Clutch.API.Application.Categorisation;
using Clutch.API.Domain.Categorisation;
using Clutch.API.Domain.Transactions;
using Clutch.API.Infrastructure.Categorisation;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore.Diagnostics;
using System.Data.Common;
using Clutch.API.Infrastructure.Persistence;
using Microsoft.Extensions.DependencyInjection;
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

    // 078 US3 scenarios 1, 2 and 4, FR-008, FR-009, FR-011, SC-004.
    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task Exact_matches_train_the_model_and_no_other_automatic_allocation_does()
    {
        var classifier = new ScenarioTests.ScriptedClassifier { Confidence = 0.91 };
        await using var factory = fixture.Factory.WithWebHostBuilder(builder =>
            builder.ConfigureTestServices(services => services.AddSingleton<ICategoryClassifier>(classifier)));
        using var user = await EngineUser.CreateAsync(factory);
        var history = await MlHistory.SeedAsync(user);
        var grooming = await user.CategoryAsync("Grooming");
        var decided = await user.SeedRowAsync("SHRI DURGA ENTERPR ALTONA NORTH AUS");
        List<Guid> exact = [];
        for (var index = 0; index < 4; index++)
        {
            exact.Add(await user.SeedRowAsync("SHRI DURGA ENTERPR ALTONA NORTH AUS"));
        }

        var merchant = await user.SeedRowAsync("SHRI DURGA ENTERPR NEWPORT AUS");
        var model = await user.SeedRowAsync("Zephyr Fitness");
        // The exact matches are made before the model first trains; they alone would not retrain it.
        await user.AllocateRowsAsync(grooming, decided);
        await user.DrainAsync();
        await history.TriggerAsync(user);
        await user.SettleAsync();
        await user.AssertAutomaticAsync(exact[0], grooming, AutomaticStage.Exact);
        await user.AssertAutomaticAsync(merchant, grooming, AutomaticStage.Merchant);
        await user.AssertAutomaticAsync(model, history.Gym, AutomaticStage.Ml);
        Assert.Equal(0.91m, (await user.RowAsync(model)).AutomaticConfidence);

        // A further manual decision retrains, now with the exact matches in place.
        var other = await user.SeedRowAsync("Unrelated Florist");
        await user.AllocateRowsAsync(history.Fuel, other);
        await user.SettleAsync();

        var examples = classifier.LastTraining;
        Assert.Equal(5, examples.Count(example => example.CategoryId == grooming));
        Assert.Equal(4, examples.Count(example => example.IsExactMatch && example.CategoryId == grooming));
        // Manual decisions, plus exact matches: never the merchant or model allocation.
        var expected = await user.QueryAsync(db => db.Transactions.CountAsync(row => row.AccountId == user.AccountId
            && (row.AllocationSource == AllocationSource.Manual || row.AutomaticStage == AutomaticStage.Exact)));
        Assert.Equal(expected, examples.Count);
        // Five examples make the category eligible, so the model can name it.
        var unsure = await user.SeedRowAsync("Zephyrine Salon AUS");
        await ScoreAsync(user);
        await user.AssertAutomaticAsync(unsure, grooming, AutomaticStage.Ml);
        // The exact and merchant stages still read manual decisions only.
        await user.AllocateRowsAsync(null, decided);
        await user.SettleAsync();
        Assert.All(
            await Task.WhenAll(exact.Select(user.RowAsync)),
            row => Assert.NotEqual(AutomaticStage.Exact, row.AutomaticStage));
        Assert.DoesNotContain(classifier.LastTraining, example => example.IsExactMatch && example.CategoryId == grooming);
    }

    // 078 US3 scenario 4, FR-015: a model that is often wrong is still used, and says how often.
    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task A_model_below_the_old_precision_target_is_stored_and_applied_from_90()
    {
        var classifier = new ScenarioTests.ScriptedClassifier { Confidence = 0.91 };
        await using var factory = fixture.Factory.WithWebHostBuilder(builder =>
            builder.ConfigureTestServices(services => services.AddSingleton<ICategoryClassifier>(classifier)));
        using var user = await EngineUser.CreateAsync(factory);
        var history = await MlHistory.SeedAsync(user);
        foreach (var index in Enumerable.Range(0, 6))
        {
            await user.SeedRowAsync($"Odd{index} Fitness", history.Fuel);
        }

        var row = await user.SeedRowAsync("Zephyr Fitness");
        await history.TriggerAsync(user);
        await user.SettleAsync();

        await user.AssertAutomaticAsync(row, history.Gym, AutomaticStage.Ml);
        var stored = await user.QueryAsync(db => db.CategorisationModels
            .AsNoTracking()
            .SingleAsync(model => model.OwnerUserId == user.UserId));
        Assert.Equal(0.90m, stored.ApplyThreshold);
        Assert.InRange(stored.CrossCheckedPrecision, 0.5m, 0.9699m);
    }

    // US2 scenario 1: one payee, told apart by the amount and the day of the month.
    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task A_transfer_shared_by_rent_and_bills_is_allocated_to_rent_by_step_3()
    {
        using var user = await EngineUser.CreateAsync(fixture);
        var rent = await user.CategoryAsync("Rent");
        var bills = await user.CategoryAsync("Bills");
        for (var month = 1; month <= 36; month++)
        {
            await user.SeedRowAsync("TRANSFER TO JOHN SMITH", rent, amount: 2000m, date: DayOfMonth(month, 1));
            await user.SeedRowAsync("TRANSFER TO JOHN SMITH", bills, amount: 78m + (month % 4), date: DayOfMonth(month, 15));
            await user.SeedRowAsync("TRANSFER TO JOHN SMITH", bills, amount: 80m, date: DayOfMonth(month, 16));
        }

        var target = await user.SeedRowAsync("TRANSFER TO JOHN SMITH", amount: 2000m, date: DayOfMonth(0, 1));
        // Seeded rows record no work; one allocation through the API starts the engine.
        await user.AllocateRowsAsync(bills, await user.SeedRowAsync("TRANSFER TO JOHN SMITH", amount: 80m, date: DayOfMonth(1, 17)));
        await user.SettleAsync();

        await user.AssertAutomaticAsync(target, rent, AutomaticStage.Ml);
        Assert.NotNull((await user.RowAsync(target)).AutomaticConfidence);
    }

    // US2 scenario 2: the month of the year contributes to the prediction.
    [Fact]
    public void The_month_of_the_year_raises_the_probability_of_december_gifts()
    {
        var classifier = new MlNetCategoryClassifier();
        var (gifts, groceries, account) = (Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());
        LearningSignal Signal(Guid category, DateOnly date) =>
            new(Guid.NewGuid(), category, DateTimeOffset.UnixEpoch, date, "KMART", 40m);
        List<LearningSignal> signals =
        [
            .. Enumerable.Range(1, 8).SelectMany(day => new[]
            {
                Signal(gifts, new DateOnly(2025, 12, day * 3)), Signal(gifts, new DateOnly(2024, 12, day * 3)),
            }),
            .. Enumerable.Range(2, 10).SelectMany(month => new[]
            {
                Signal(groceries, new DateOnly(2025, month, 3)), Signal(groceries, new DateOnly(2025, month, 18)),
                Signal(groceries, new DateOnly(2025, month, 24)),
            }),
        ];
        CategoryFeatures Features(DateOnly date, IEnumerable<LearningSignal> history) =>
            new("KMART", "KMART", TransactionDirection.Outgoing, account, 40m, date, [.. history]);
        var model = classifier.Load(classifier.Train(
            [.. signals.Select(own => new TrainingExample(
                Features(own.TransactionDate, signals.Where(other => other != own)), own.CategoryId, 1f))],
            CancellationToken.None));

        var scores = model.Score([
            Features(new DateOnly(2026, 12, 9), signals), Features(new DateOnly(2026, 6, 9), signals)]);

        Assert.True(scores[0][gifts] > scores[1][gifts] + 0.05, $"{scores[0][gifts]:0.000} {scores[1][gifts]:0.000}");
    }

    // US2 scenarios 3 and 4, US3 scenario 6: the stored confidence, and updates that change only it.
    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task Step_3_stores_the_weighted_probability_and_updates_it_without_an_audit_entry()
    {
        var classifier = new ScenarioTests.ScriptedClassifier();
        await using var factory = fixture.Factory.WithWebHostBuilder(builder =>
            builder.ConfigureTestServices(services => services.AddSingleton<ICategoryClassifier>(classifier)));
        using var user = await EngineUser.CreateAsync(factory);
        var history = await MlHistory.SeedAsync(user);
        var pool = await user.CategoryAsync("Pool");
        foreach (var index in Enumerable.Range(0, 6))
        {
            await user.SeedRowAsync($"Lane{index} Pool", pool);
        }

        // Its decisions disagree, so steps 1 and 2 pass it on.
        await user.SeedRowAsync("Zephyr Fitness", history.Gym);
        await user.SeedRowAsync("Zephyr Fitness", history.Fuel);
        var shared = await user.SeedRowAsync("Zephyr Fitness");
        // No match at all: scored on its own features.
        var alone = await user.SeedRowAsync("Zephyrus Fitness");
        await history.TriggerAsync(user);
        await user.SettleAsync();

        await user.AssertAutomaticAsync(shared, history.Gym, AutomaticStage.Ml);
        await user.AssertAutomaticAsync(alone, history.Gym, AutomaticStage.Ml);
        // 0.95 for Gym, weighted with the match's two categories and renormalised: 1.9 / 1.975.
        Assert.Equal(0.9620m, (await user.RowAsync(shared)).AutomaticConfidence);
        Assert.Equal(0.95m, (await user.RowAsync(alone)).AutomaticConfidence);
        Assert.Contains(await user.AuditsAsync("TransactionAutoCategorise"), text => text.EndsWith(
            "confidence 0.962. Confidence 96%.", StringComparison.Ordinal));

        // Kept at a new probability (0.70 or more): only the confidence changes.
        classifier.Confidence = 0.81;
        var before = await user.RowAsync(alone);
        var audits = (await user.AuditsAsync("TransactionAutoCategorise")).Count;
        var view = (await user.StateAsync()).ViewRevision;
        await ScoreAsync(user);

        var after = await user.RowAsync(alone);
        Assert.Equal(history.Gym, after.CategoryNodeId);
        Assert.Equal(0.81m, after.AutomaticConfidence);
        Assert.Equal(before.AllocationVersion + 1, after.AllocationVersion);
        Assert.Equal(audits, (await user.AuditsAsync("TransactionAutoCategorise")).Count);
        Assert.True((await user.StateAsync()).ViewRevision > view);

        // A step 3 row with no stored confidence, as the release leaves it, gets one.
        await user.QueryAsync(db => db.Transactions
            .Where(row => row.Id == alone)
            .ExecuteUpdateAsync(setters => setters.SetProperty(row => row.AutomaticConfidence, (decimal?)null)));
        await ScoreAsync(user);

        var filled = await user.RowAsync(alone);
        Assert.Equal(0.81m, filled.AutomaticConfidence);
        Assert.Equal(after.AllocationVersion + 1, filled.AllocationVersion);
        Assert.Equal(audits, (await user.AuditsAsync("TransactionAutoCategorise")).Count);

        // Below the apply threshold stays Unallocated.
        classifier.Confidence = 0.5;
        var unsure = await user.SeedRowAsync("Zephyrine Fitness");
        await ScoreAsync(user);
        await user.AssertUnallocatedAsync(unsure);
    }

    // DOT-002: the confidences of a batch are written together, never one statement per row.
    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task A_batch_of_new_confidences_is_written_in_one_statement()
    {
        var classifier = new ScenarioTests.ScriptedClassifier { Confidence = 0.9 };
        var writes = new ConfidenceWrites();
        await using var factory = fixture.Factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
        {
            services.AddSingleton<ICategoryClassifier>(classifier);
            services.ConfigureDbContext<AppDbContext>(options => options.AddInterceptors(writes));
        }));
        using var user = await EngineUser.CreateAsync(factory);
        var history = await MlHistory.SeedAsync(user);
        List<Guid> rows = [];
        foreach (var name in new[] { "Zephyr Fitness", "Zephyrus Fitness", "Zephyrine Fitness" })
        {
            rows.Add(await user.SeedRowAsync(name));
        }

        await history.TriggerAsync(user);
        await user.SettleAsync();
        classifier.Confidence = 0.81;
        writes.Count = 0;
        await ScoreAsync(user);

        Assert.Equal(1, writes.Count);
        foreach (var row in rows)
        {
            Assert.Equal(0.81m, (await user.RowAsync(row)).AutomaticConfidence);
        }
    }

    private sealed class ConfidenceWrites : DbCommandInterceptor
    {
        public int Count;

        public override ValueTask<InterceptionResult<int>> NonQueryExecutingAsync(
            DbCommand command, CommandEventData eventData, InterceptionResult<int> result,
            CancellationToken cancellationToken = default)
        {
            Record(command);
            return ValueTask.FromResult(result);
        }

        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
            DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result,
            CancellationToken cancellationToken = default)
        {
            Record(command);
            return ValueTask.FromResult(result);
        }

        private void Record(DbCommand command)
        {
            if (command.CommandText.Contains("UPDATE", StringComparison.Ordinal)
                && command.CommandText.Contains("[AutomaticConfidence] =", StringComparison.Ordinal))
            {
                Interlocked.Increment(ref Count);
            }
        }
    }

    private static async Task ScoreAsync(EngineUser user)
    {
        await user.QueryAsync(db => db.CategorisationStates
            .Where(state => state.OwnerUserId == user.UserId)
            .ExecuteUpdateAsync(setters => setters.SetProperty(state => state.ScoringPending, true)));
        await user.DrainAsync();
    }

    private static DateOnly DayOfMonth(int monthsAgo, int day)
    {
        var month = DateTime.UtcNow.AddMonths(-monthsAgo);
        return new DateOnly(month.Year, month.Month, day);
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

using System.Collections.Concurrent;
using System.Diagnostics.Metrics;
using System.Text;
using Clutch.API.Application.Categorisation;
using Clutch.API.Domain.Categorisation;
using Clutch.API.Domain.Transactions;
using Clutch.API.Infrastructure.Categorisation;
using Clutch.API.Tests.Integration.Accounts;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static Clutch.API.Tests.Integration.Mortgages.MortgageTestSupport;

namespace Clutch.API.Tests.Integration.Categorisation;

/// <summary>The scenarios that need a model whose confidence the test chooses.</summary>
[Collection(SqlServerCollection.Name)]
public sealed class ScenarioTests(SqlServerFixture fixture)
{
    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task An_ml_row_is_retained_from_seventy_percent_and_withdrawn_below_it()
    {
        var classifier = new ScriptedClassifier();
        await using var factory = With(classifier);
        var (user, history, row) = await ModelledAsync(factory);
        using var client = user;

        classifier.Confidence = 0.75;
        await ScoreAgainAsync(user);
        await user.AssertAutomaticAsync(row, history.Gym, AutomaticStage.Ml);

        classifier.Confidence = 0.5;
        await ScoreAgainAsync(user);
        await user.AssertUnallocatedAsync(row);
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task A_new_decision_replaces_an_ml_row_at_once_and_a_failed_training_keeps_the_model()
    {
        var classifier = new ScriptedClassifier();
        await using var factory = With(classifier);
        var (user, history, row) = await ModelledAsync(factory);
        using var client = user;
        classifier.Broken = true;

        await user.AllocateRowsAsync(history.Fuel, await user.SeedRowAsync("Zephyr Fitness"));
        await user.DrainAsync();

        // Exact matching takes the row before any retraining.
        await user.AssertAutomaticAsync(row, history.Fuel, AutomaticStage.Exact);
        await user.QuietAsync();
        Assert.Equal("failed", (await user.RunAsync(fromSignal: false))!.Outcome);
        Assert.True(await user.QueryAsync(db =>
            db.CategorisationModels.AnyAsync(model => model.OwnerUserId == user.UserId)));
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task Matches_are_announced_before_training_and_later_runs_wait_for_an_overdue_one()
    {
        var classifier = new ScriptedClassifier();
        await using var factory = With(classifier);
        using var user = await EngineUser.CreateAsync(factory);
        var history = await MlHistory.SeedAsync(user);
        var waiting = await user.SeedRowAsync("Netflix");
        await user.AllocateRowsAsync(history.Gym, await user.SeedRowAsync("Netflix"));
        await history.TriggerAsync(user);
        await user.QuietAsync();
        classifier.Hold();

        var training = Task.Run(() => user.RunAsync(fromSignal: false));
        try
        {
            await classifier.Held.WaitAsync(TimeSpan.FromSeconds(60));
            await user.AssertAutomaticAsync(waiting, history.Gym, AutomaticStage.Exact);
            Assert.Equal(1, (await user.StateAsync()).ViewRevision);
            using var summary = await user.Client.GetAsync("/api/budget-review?month=2026-01")
                .WaitAsync(TimeSpan.FromSeconds(10));
            Assert.True(summary.IsSuccessStatusCode);
            // As an overdue run holds its lease: nothing replaces it, not even a new decision.
            await user.QueryAsync(db => db.CategorisationStates
                .Where(state => state.OwnerUserId == user.UserId)
                .ExecuteUpdateAsync(setters => setters.SetProperty(state => state.RunIsOverdue, true)));
            await user.AllocateRowsAsync(history.Gym, await user.SeedRowAsync("Spotify"))
                .WaitAsync(TimeSpan.FromSeconds(10));
            Assert.Null(await user.RunAsync());
        }
        finally
        {
            classifier.Release();
        }

        Assert.Equal("succeeded", (await training)!.Outcome);
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task Another_instance_picks_up_due_ml_work_and_an_expired_lease()
    {
        var classifier = new ScriptedClassifier();
        await using var factory = With(classifier);
        using var user = await EngineUser.CreateAsync(factory);
        var history = await MlHistory.SeedAsync(user);
        var row = await user.SeedRowAsync("Zephyr Fitness");
        await history.TriggerAsync(user);
        await user.QuietAsync();
        Guid? dead = Guid.NewGuid();
        DateTimeOffset? expired = DateTimeOffset.UtcNow.AddMinutes(-1);
        await user.QueryAsync(db => db.CategorisationStates
            .Where(state => state.OwnerUserId == user.UserId)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(state => state.RunId, dead)
                .SetProperty(state => state.RunLeaseExpiresAtUtc, expired)));
        var worker = ActivatorUtilities.CreateInstance<CategorisationWorker>(factory.Services);

        await worker.PollOnceAsync(CancellationToken.None);

        var deadline = DateTime.UtcNow.AddSeconds(30);
        while ((await user.RowAsync(row)).CategoryNodeId is null && DateTime.UtcNow < deadline)
        {
            await Task.Delay(200);
        }

        await user.AssertAutomaticAsync(row, history.Gym, AutomaticStage.Ml);
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task A_retry_is_counted_as_a_retry_run_and_a_stopped_run_apart_from_a_failure()
    {
        using var user = await EngineUser.CreateAsync(fixture);
        var gym = await user.CategoryAsync("Gym");
        await user.AllocateRowsAsync(gym, await user.SeedRowAsync("Snap Fitness"));
        await user.SeedRowAsync("Snap Fitness");
        var tags = new ConcurrentBag<string>();
        using var listener = new MeterListener
        {
            InstrumentPublished = (instrument, meters) =>
            {
                if (instrument.Meter.Name == CategorisationMetrics.MeterName
                    && instrument.Name.EndsWith("runs.duration", StringComparison.Ordinal))
                {
                    meters.EnableMeasurementEvents(instrument);
                }
            },
        };
        listener.SetMeasurementEventCallback<double>((_, _, values, _) =>
            tags.Add(string.Join(",", values.ToArray().Select(tag => $"{tag.Key}={tag.Value}"))));
        listener.Start();
        using var stopping = new CancellationTokenSource();
        try
        {
            user.Runner.BeforeBatchCommit = _ => throw new InvalidOperationException("Broken batch.");
            await user.RunAsync();
            await user.QueryAsync(db => db.CategorisationWorkItems
                .Where(item => item.OwnerUserId == user.UserId)
                .ExecuteUpdateAsync(setters => setters
                    .SetProperty(item => item.RetryNotBeforeUtc, (DateTimeOffset?)null)));
            user.Runner.BeforeBatchCommit = token =>
            {
                stopping.Cancel();
                token.ThrowIfCancellationRequested();
                return Task.CompletedTask;
            };
            var stopped = await user.Runner.RunAsync(user.UserId, "manual", true, stopping.Token);
            Assert.Equal("stopped", stopped!.Outcome);
        }
        finally
        {
            user.Runner.BeforeBatchCommit = null;
        }

        Assert.Contains(tags, item => item.Contains("trigger=manual", StringComparison.Ordinal)
            && item.Contains("outcome=failed", StringComparison.Ordinal));
        Assert.Contains(tags, item => item.Contains("trigger=retry", StringComparison.Ordinal)
            && item.Contains("outcome=stopped", StringComparison.Ordinal));
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task Renaming_keeps_categorisations_and_another_users_category_is_never_used()
    {
        using var user = await EngineUser.CreateAsync(fixture);
        using var other = await EngineUser.CreateAsync(fixture);
        var gym = await user.CategoryAsync("Gym");
        var foreign = await other.CategoryAsync("Theirs");
        var chosen = await user.SeedRowAsync("Snap Fitness");
        var matched = await user.SeedRowAsync("Snap Fitness");
        await user.AllocateRowsAsync(gym, chosen);
        await user.DrainAsync();

        using var renamed = await SendAsync(
            user.Client, HttpMethod.Put, $"/api/category-nodes/{gym}", new { name = "Fitness" });
        await user.DrainAsync();
        await user.AssertAutomaticAsync(matched, gym, AutomaticStage.Exact);

        // A decision pointing at another user's category teaches nothing that can be applied.
        await user.QueryAsync(db => db.Transactions
            .Where(row => row.Id == chosen)
            .ExecuteUpdateAsync(setters => setters.SetProperty(row => row.CategoryNodeId, (Guid?)foreign)));
        var later = await user.SeedRowAsync("Snap Fitness");
        await user.QueryAsync(async db =>
        {
            db.CategorisationWorkItems.Add(CategorisationWorkItem.ForAll(user.UserId, DateTimeOffset.UtcNow));
            return await db.SaveChangesAsync();
        });
        await user.DrainAsync();
        await user.AssertUnallocatedAsync(later);
    }

    private WebApplicationFactory<Program> With(ICategoryClassifier classifier) =>
        fixture.Factory.WithWebHostBuilder(builder =>
            builder.ConfigureTestServices(services => services.AddSingleton(classifier)));

    private static async Task<(EngineUser User, MlHistory History, Guid Row)> ModelledAsync(
        WebApplicationFactory<Program> factory)
    {
        var user = await EngineUser.CreateAsync(factory);
        var history = await MlHistory.SeedAsync(user);
        var row = await user.SeedRowAsync("Zephyr Fitness");
        await history.TriggerAsync(user);
        await user.SettleAsync();
        await user.AssertAutomaticAsync(row, history.Gym, AutomaticStage.Ml);
        return (user, history, row);
    }

    private static async Task ScoreAgainAsync(EngineUser user)
    {
        await user.QueryAsync(db => db.CategorisationStates
            .Where(state => state.OwnerUserId == user.UserId)
            .ExecuteUpdateAsync(setters => setters.SetProperty(state => state.ScoringPending, true)));
        await user.DrainAsync();
    }

    // Predicts by the last word of the description, with the confidence the test sets for new names.
    internal sealed class ScriptedClassifier : ICategoryClassifier
    {
        private readonly TaskCompletionSource _held = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private readonly ManualResetEventSlim _gate = new(initialState: true);

        public double Confidence { get; set; } = 0.95;

        public bool Broken { get; set; }

        public Task Held => _held.Task;

        /// <summary>What the last model trained was given.</summary>
        public IReadOnlyList<TrainingExample> LastTraining { get; private set; } = [];

        public int FormatVersion => 1;

        public void Hold() => _gate.Reset();

        public void Release() => _gate.Set();

        public byte[] Train(IReadOnlyList<TrainingExample> examples, CancellationToken cancellationToken)
        {
            if (!_gate.IsSet)
            {
                _held.TrySetResult();
                _gate.Wait(TimeSpan.FromSeconds(60), cancellationToken);
            }

            if (Broken)
            {
                throw new InvalidOperationException("Training failed.");
            }

            LastTraining = examples;
            var words = examples
                .GroupBy(example => LastWord(example.Features.DescriptionKey))
                .Select(group => $"{group.Key}={group.GroupBy(item => item.CategoryId).MaxBy(item => item.Count())!.Key}");
            return Encoding.UTF8.GetBytes(string.Join(';', words));
        }

        public ICategoryModel Load(byte[] model) =>
            new Model(this, Encoding.UTF8.GetString(model)
                .Split(';')
                .Select(pair => pair.Split('='))
                .ToDictionary(pair => pair[0], pair => Guid.Parse(pair[1])));

        private static string LastWord(string key) => key.Split(' ')[^1];

        private sealed class Model(ScriptedClassifier owner, Dictionary<string, Guid> words) : ICategoryModel
        {
            public IReadOnlyList<IReadOnlyDictionary<Guid, double>> Score(IReadOnlyList<CategoryFeatures> features) =>
                [.. features.Select(feature =>
                {
                    var categories = words.Values.Distinct().ToList();
                    var confidence = feature.DescriptionKey.StartsWith("ZEPHYR", StringComparison.Ordinal)
                        ? owner.Confidence
                        : 0.95;
                    var known = words.TryGetValue(LastWord(feature.DescriptionKey), out var match);
                    return categories.ToDictionary(
                        category => category,
                        category => !known
                            ? 1d / categories.Count
                            : category == match ? confidence : (1 - confidence) / Math.Max(1, categories.Count - 1));
                })];
        }
    }
}

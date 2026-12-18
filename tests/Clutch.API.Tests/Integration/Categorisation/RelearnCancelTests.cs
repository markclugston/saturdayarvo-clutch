using Clutch.API.Application.Categorisation;
using Clutch.API.Infrastructure.Categorisation;
using Microsoft.Data.SqlClient;
using Clutch.API.Domain.Categorisation;
using Clutch.API.Domain.Transactions;
using Clutch.API.Tests.Integration.Accounts;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static Clutch.API.Tests.Integration.Categorisation.ConcurrencyTests;

namespace Clutch.API.Tests.Integration.Categorisation;

internal static class RelearnApi
{
    public static async Task<T> WithServiceAsync<T>(EngineUser user, Func<RelearnService, Task<T>> action)
    {
        await using var scope = user.Factory.Services.CreateAsyncScope();
        return await action(scope.ServiceProvider.GetRequiredService<RelearnService>());
    }

    public static Task<RelearnStatus> StartAsync(EngineUser user) =>
        WithServiceAsync(user, service => service.StartAsync(user.UserId, CancellationToken.None));

    public static Task<RelearnStatus?> CancelAsync(EngineUser user) =>
        WithServiceAsync(user, service => service.CancelAsync(user.UserId, CancellationToken.None));

    public static Task<RelearnStatus?> StatusAsync(EngineUser user) =>
        WithServiceAsync(user, service => service.GetAsync(user.UserId, CancellationToken.None));

    public static Task<CategorisationRelearn> RowAsync(EngineUser user) =>
        user.QueryAsync(db => db.CategorisationRelearns.AsNoTracking().SingleAsync(item => item.OwnerUserId == user.UserId));

    public static Task<int> ModelVersionAsync(EngineUser user) =>
        user.QueryAsync(db => db.CategorisationModels
            .Where(model => model.OwnerUserId == user.UserId)
            .Select(model => model.ModelVersion)
            .SingleAsync());

    public static async Task WaitForAsync(Func<Task<bool>> condition, int seconds = 30)
    {
        var deadline = DateTime.UtcNow.AddSeconds(seconds);
        while (!await condition())
        {
            Assert.True(DateTime.UtcNow < deadline, "The condition was not met in time.");
            await Task.Delay(100);
        }
    }
}

/// <summary>Cancelling, restarting and the heartbeat of a full relearn (FR-045, FR-046, FR-049).</summary>
[Collection(SqlServerCollection.Name)]
public sealed class RelearnCancelTests(SqlServerFixture fixture)
{
    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task Cancelling_while_training_keeps_the_previous_model_and_beats_every_few_seconds()
    {
        await using var database = await SnapshotDatabase.CreateAsync(fixture);
        var classifier = new HeldClassifier();
        await using var factory = database.Factory.WithWebHostBuilder(builder =>
            builder.ConfigureTestServices(services => services.AddSingleton<ICategoryClassifier>(classifier)));
        using var user = await EngineUser.CreateAsync(factory);
        var history = await MlHistory.SeedAsync(user);
        classifier.Release();
        await history.TriggerAsync(user);
        await user.SettleAsync();
        var before = await RelearnApi.ModelVersionAsync(user);
        classifier.Hold();

        await RelearnApi.StartAsync(user);
        var run = Task.Run(() => user.RunAsync(fromSignal: false));
        await classifier.Started.WaitAsync(TimeSpan.FromSeconds(60));
        var running = await RelearnApi.StatusAsync(user);
        Assert.Equal("Running", running!.State);
        Assert.Equal("Relearning", running.Phase);

        // The run is held in training; its heartbeat still advances (FR-046).
        await Task.Delay(TimeSpan.FromSeconds(6));
        var beat = (await RelearnApi.RowAsync(user)).HeartbeatAtUtc;
        Assert.True(beat > DateTimeOffset.UtcNow.AddSeconds(-5.5), $"The last heartbeat was {beat}.");

        var cancelling = await RelearnApi.CancelAsync(user);
        Assert.Equal("Cancelling", cancelling!.State);
        // A second press changes nothing.
        var again = await RelearnApi.CancelAsync(user);
        Assert.Contains(again!.State, new[] { "Cancelling", "Cancelled" });
        await run.WaitAsync(TimeSpan.FromSeconds(60));

        var status = await RelearnApi.StatusAsync(user);
        Assert.Equal("Cancelled", status!.State);
        Assert.Equal(before, await RelearnApi.ModelVersionAsync(user));
        Assert.False((await user.StateAsync()).RunIsRelearn);
    }
}

/// <summary>Cancelling a full relearn while it checks and between batches (FR-046, SC-007, SC-008).</summary>
[Collection(SqlServerCollection.Name)]
public sealed class RelearnSafePointTests(SqlServerFixture fixture)
{
    // FR-046: the training that just finished is discarded when the cancel arrived before the monitor saw it.
    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task A_cancel_that_arrives_as_training_ends_keeps_the_previous_model()
    {
        var classifier = new CallbackClassifier();
        await using var factory = fixture.Factory.WithWebHostBuilder(builder =>
            builder.ConfigureTestServices(services => services.AddSingleton<ICategoryClassifier>(classifier)));
        using var user = await EngineUser.CreateAsync(factory);
        var history = await MlHistory.SeedAsync(user);
        await history.TriggerAsync(user);
        await user.SettleAsync();
        var before = await RelearnApi.ModelVersionAsync(user);

        var calls = 0;
        classifier.Training = () =>
        {
            // The last of the folds and the final fit.
            if (++calls == CategorisationSettings.RelearnTrainingSteps)
            {
                RelearnApi.CancelAsync(user).GetAwaiter().GetResult();
            }
        };
        await RelearnApi.StartAsync(user);
        await user.RunAsync(fromSignal: false);

        Assert.Equal("Cancelled", (await RelearnApi.StatusAsync(user))!.State);
        Assert.Equal(before, await RelearnApi.ModelVersionAsync(user));
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task Cancelling_while_checking_changes_nothing_and_checking_keeps_beating()
    {
        var classifier = new HeldClassifier();
        await using var factory = fixture.Factory.WithWebHostBuilder(builder =>
            builder.ConfigureTestServices(services => services.AddSingleton<ICategoryClassifier>(classifier)));
        using var user = await EngineUser.CreateAsync(factory);
        var history = await MlHistory.SeedAsync(user);
        classifier.Release();
        await history.TriggerAsync(user);
        await user.SettleAsync();
        var untouched = await user.SeedRowAsync("Amber Fitness");
        classifier.Hold();
        await RelearnApi.StartAsync(user);
        var run = Task.Run(() => user.RunAsync(fromSignal: false));
        await classifier.Started.WaitAsync(TimeSpan.FromSeconds(60));

        // The training signals are already read; an exclusive lock now holds the Checking phase's read.
        await using (var connection = new SqlConnection(fixture.ConnectionString))
        {
            await connection.OpenAsync();
            await using var transaction = (SqlTransaction)await connection.BeginTransactionAsync();
            await using (var command = connection.CreateCommand())
            {
                command.Transaction = transaction;
                command.CommandText = "SELECT TOP (0) 1 FROM Transactions WITH (TABLOCKX, HOLDLOCK)";
                await command.ExecuteNonQueryAsync();
            }

            classifier.Release();
            await RelearnApi.WaitForAsync(async () => (await RelearnApi.RowAsync(user)).Phase == RelearnPhase.Checking);
            await Task.Delay(TimeSpan.FromSeconds(7));
            var beat = (await RelearnApi.RowAsync(user)).HeartbeatAtUtc;
            Assert.True(beat > DateTimeOffset.UtcNow.AddSeconds(-5.5), $"The last heartbeat was {beat}.");
            Assert.Equal("Cancelling", (await RelearnApi.CancelAsync(user))!.State);
            await transaction.RollbackAsync();
        }

        await run.WaitAsync(TimeSpan.FromSeconds(60));

        Assert.Equal("Cancelled", (await RelearnApi.StatusAsync(user))!.State);
        await user.AssertUnallocatedAsync(untouched);
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task Cancelling_mid_batch_finishes_the_batch_and_leaves_the_rest()
    {
        using var user = await EngineUser.CreateAsync(fixture);
        await SeedMatchesAsync(user, 1_600);
        await RelearnApi.StartAsync(user);
        Task<RelearnStatus?>? cancel = null;
        user.Runner.BeforeBatchCommit = async _ =>
        {
            if (cancel is null)
            {
                // The cancel queues behind the open batch, so it lands as the batch commits.
                cancel = Task.Run(() => RelearnApi.CancelAsync(user));
                await Task.Delay(TimeSpan.FromSeconds(1), CancellationToken.None);
            }
        };
        try
        {
            await user.RunAsync(fromSignal: false);
        }
        finally
        {
            user.Runner.BeforeBatchCommit = null;
        }

        await cancel!;
        var status = await RelearnApi.StatusAsync(user);
        Assert.Equal("Cancelled", status!.State);
        Assert.True(status.Done >= CategorisationSettings.BatchSize && status.Done < status.Total, $"Done {status.Done}");
        Assert.Equal(0, status.Done % CategorisationSettings.BatchSize);
        Assert.Equal(1_600, status.Total);
        Assert.Equal(status.Done, await AutomaticCountAsync(user));
    }

    // FR-047, 074 FR-064: a batch that fails every attempt is counted, and progress still beats between attempts.
    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task A_batch_that_keeps_failing_is_counted_as_skipped_and_reallocating_keeps_beating()
    {
        using var user = await EngineUser.CreateAsync(fixture);
        await SeedMatchesAsync(user, 3);
        await RelearnApi.StartAsync(user);
        var attempts = 0;
        user.Runner.BeforeBatchCommit = _ => Interlocked.Increment(ref attempts) <= CategorisationSettings.MaximumFailedAttempts
            ? throw new InvalidOperationException("Broken batch.")
            : Task.CompletedTask;
        try
        {
            var run = Task.Run(() => user.RunAsync(fromSignal: false));
            // The third failure is followed by the 30 s delay.
            await RelearnApi.WaitForAsync(() => Task.FromResult(Volatile.Read(ref attempts) == 3));
            await Task.Delay(TimeSpan.FromSeconds(8));
            var beat = (await RelearnApi.RowAsync(user)).HeartbeatAtUtc;
            Assert.True(beat > DateTimeOffset.UtcNow.AddSeconds(-5.5), $"The last heartbeat was {beat}.");
            await run.WaitAsync(TimeSpan.FromSeconds(90));
        }
        finally
        {
            user.Runner.BeforeBatchCommit = null;
        }

        var status = await RelearnApi.StatusAsync(user);
        Assert.Equal("Completed", status!.State);
        Assert.Equal(3, status.Skipped);
        Assert.Equal(0, await AutomaticCountAsync(user));
    }

    private static async Task SeedMatchesAsync(EngineUser user, int count)
    {
        var gym = await user.CategoryAsync("Gym");
        await user.SeedRowAsync("Snap Fitness", gym);
        await user.QueryAsync(async db =>
        {
            for (var index = 0; index < count; index++)
            {
                Assert.True(Transaction.TryCreate(
                    user.AccountId, new DateOnly(2025, 1, 1).AddDays(index / 7), "Snap Fitness", 10m,
                    TransactionDirection.Outgoing, null, (index % 7) + 1, DateTimeOffset.UtcNow, out var row));
                db.Transactions.Add(row!);
            }

            return await db.SaveChangesAsync();
        });
    }

    private static Task<int> AutomaticCountAsync(EngineUser user) =>
        user.QueryAsync(db => db.Transactions.CountAsync(row =>
            row.AccountId == user.AccountId && row.AllocationSource == AllocationSource.Automatic));

    // Calls back as each fold or final fit is trained.
    private sealed class CallbackClassifier : ICategoryClassifier
    {
        private readonly MlNetCategoryClassifier _inner = new();

        public Action? Training { get; set; }

        public int FormatVersion => _inner.FormatVersion;

        public byte[] Train(IReadOnlyList<TrainingExample> examples, CancellationToken cancellationToken)
        {
            var model = _inner.Train(examples, cancellationToken);
            Training?.Invoke();
            return model;
        }

        public ICategoryModel Load(byte[] model) => _inner.Load(model);
    }
}

/// <summary>One full relearn runs at a time, in a background slot; the rest wait (074 FR-060, 075 FR-048).</summary>
[Collection(SqlServerCollection.Name)]
public sealed class RelearnCapacityTests(SqlServerFixture fixture)
{
    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task A_relearn_stays_waiting_while_no_background_slot_is_free()
    {
        await using var database = await SnapshotDatabase.CreateAsync(fixture);
        var classifier = new HeldClassifier();
        await using var factory = database.Factory.WithWebHostBuilder(builder =>
            builder.ConfigureTestServices(services => services.AddSingleton<ICategoryClassifier>(classifier)));
        var busy = new List<Task>();
        var others = new List<EngineUser>();
        for (var index = 0; index < CategorisationSettings.MaximumConcurrentBackgroundRuns; index++)
        {
            var other = await EngineUser.CreateAsync(factory);
            var history = await MlHistory.SeedAsync(other);
            await history.TriggerAsync(other);
            await other.QuietAsync();
            others.Add(other);
        }

        using var user = await EngineUser.CreateAsync(factory);
        await user.SeedRowAsync("Only One");
        foreach (var other in others)
        {
            busy.Add(Task.Run(() => other.RunAsync(fromSignal: false)));
        }

        await classifier.Started.WaitAsync(TimeSpan.FromSeconds(60));
        // The other runs hold their slots while they queue for the one training slot.
        await Task.Delay(TimeSpan.FromSeconds(3));
        await RelearnApi.StartAsync(user);
        await user.RunAsync(fromSignal: false).WaitAsync(TimeSpan.FromSeconds(30));

        var row = await RelearnApi.RowAsync(user);
        Assert.Equal(RelearnState.Waiting, row.State);
        Assert.Null(row.StartedAtUtc);

        classifier.Release();
        await Task.WhenAll(busy).WaitAsync(TimeSpan.FromSeconds(120));
        await user.RunAsync(fromSignal: false);
        Assert.Equal("Completed", (await RelearnApi.StatusAsync(user))!.State);
        others.ForEach(other => other.Dispose());
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task Only_one_relearn_runs_at_a_time_and_a_waiting_one_holds_nothing_up()
    {
        await using var database = await SnapshotDatabase.CreateAsync(fixture);
        var classifier = new HeldClassifier();
        await using var factory = database.Factory.WithWebHostBuilder(builder =>
            builder.ConfigureTestServices(services => services.AddSingleton<ICategoryClassifier>(classifier)));
        using var first = await EngineUser.CreateAsync(factory);
        var history = await MlHistory.SeedAsync(first);
        classifier.Release();
        await history.TriggerAsync(first);
        await first.SettleAsync();
        classifier.Hold();
        await RelearnApi.StartAsync(first);
        var running = Task.Run(() => first.RunAsync(fromSignal: false));
        await classifier.Started.WaitAsync(TimeSpan.FromSeconds(60));

        using var second = await EngineUser.CreateAsync(factory);
        var gym = await second.CategoryAsync("Gym");
        var decided = await second.SeedRowAsync("Snap Fitness");
        var matching = await second.SeedRowAsync("Snap Fitness");
        await RelearnApi.StartAsync(second);
        await second.AllocateRowsAsync(gym, decided);
        var worker = ActivatorUtilities.CreateInstance<CategorisationWorker>(factory.Services);
        await worker.PollOnceAsync(CancellationToken.None);

        // Its own other work runs while its relearn waits for the first one to end.
        await RelearnApi.WaitForAsync(async () => (await second.RowAsync(matching)).CategoryNodeId == gym);
        Assert.Equal(RelearnState.Waiting, (await RelearnApi.RowAsync(second)).State);
        Assert.Equal(RelearnState.Running, (await RelearnApi.RowAsync(first)).State);

        classifier.Release();
        await running.WaitAsync(TimeSpan.FromSeconds(120));
        await RelearnApi.WaitForAsync(async () =>
        {
            await worker.PollOnceAsync(CancellationToken.None);
            return (await RelearnApi.RowAsync(second)).State == RelearnState.Completed;
        });
    }
}

/// <summary>How a full relearn shares the user's engine with other runs (FR-047, FR-048).</summary>
[Collection(SqlServerCollection.Name)]
public sealed class RelearnCoexistenceTests(SqlServerFixture fixture)
{
    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task A_relearn_replaces_a_run_that_is_not_overdue()
    {
        await using var database = await SnapshotDatabase.CreateAsync(fixture);
        var classifier = new HeldClassifier();
        await using var factory = database.Factory.WithWebHostBuilder(builder =>
            builder.ConfigureTestServices(services => services.AddSingleton<ICategoryClassifier>(classifier)));
        using var user = await EngineUser.CreateAsync(factory);
        var history = await MlHistory.SeedAsync(user);
        await history.TriggerAsync(user);
        await user.QuietAsync();
        var training = Task.Run(() => user.RunAsync(fromSignal: false));
        await classifier.Started.WaitAsync(TimeSpan.FromSeconds(60));

        await RelearnApi.StartAsync(user);
        classifier.Release();
        var relearn = await user.RunAsync().WaitAsync(TimeSpan.FromSeconds(60));
        var older = await training.WaitAsync(TimeSpan.FromSeconds(60));

        Assert.Equal("stopped", older!.Outcome);
        Assert.NotNull(relearn);
        Assert.Equal("Completed", (await RelearnApi.StatusAsync(user))!.State);
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task A_relearn_waits_behind_an_overdue_run()
    {
        using var user = await EngineUser.CreateAsync(fixture);
        var group = await user.CategoryAsync("Group");
        await user.AllocateRowsAsync(group, await user.SeedRowAsync("Anything"));
        await user.DrainAsync();
        Guid? runId = Guid.NewGuid();
        DateTimeOffset? lease = DateTimeOffset.UtcNow.AddMinutes(5);
        await user.QueryAsync(db => db.CategorisationStates
            .Where(state => state.OwnerUserId == user.UserId)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(state => state.RunId, runId)
                .SetProperty(state => state.RunIsOverdue, true)
                .SetProperty(state => state.RunLeaseExpiresAtUtc, lease)));
        await RelearnApi.StartAsync(user);

        var result = await user.RunAsync(fromSignal: false);

        Assert.Null(result);
        Assert.Equal("Waiting", (await RelearnApi.StatusAsync(user))!.State);
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task Other_work_waits_behind_a_relearn_and_a_manual_allocation_during_it_wins()
    {
        await using var database = await SnapshotDatabase.CreateAsync(fixture);
        var classifier = new HeldClassifier();
        await using var factory = database.Factory.WithWebHostBuilder(builder =>
            builder.ConfigureTestServices(services => services.AddSingleton<ICategoryClassifier>(classifier)));
        using var user = await EngineUser.CreateAsync(factory);
        var history = await MlHistory.SeedAsync(user);
        classifier.Release();
        await history.TriggerAsync(user);
        await user.SettleAsync();
        var target = await user.SeedRowAsync("Zephyr Fitness");
        await user.SettleAsync();
        classifier.Hold();
        await RelearnApi.StartAsync(user);
        var relearn = Task.Run(() => user.RunAsync(fromSignal: false));
        await classifier.Started.WaitAsync(TimeSpan.FromSeconds(60));

        // Other work finds the lease held and leaves; the user's own allocation saves at once.
        await user.AllocateRowsAsync(history.Fuel, target).WaitAsync(TimeSpan.FromSeconds(10));
        Assert.Null(await user.RunAsync().WaitAsync(TimeSpan.FromSeconds(10)));
        classifier.Release();
        await relearn.WaitAsync(TimeSpan.FromSeconds(60));
        await user.SettleAsync();

        var row = await user.RowAsync(target);
        Assert.Equal(history.Fuel, row.CategoryNodeId);
        Assert.Equal(AllocationSource.Manual, row.AllocationSource);
        Assert.Equal("Completed", (await RelearnApi.StatusAsync(user))!.State);
    }
}

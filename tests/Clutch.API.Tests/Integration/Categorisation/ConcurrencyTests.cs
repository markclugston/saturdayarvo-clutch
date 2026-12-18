using System.Diagnostics;
using System.Net;
using Clutch.API.Application.Categorisation;
using Clutch.API.Domain.Categorisation;
using Clutch.API.Domain.Transactions;
using Clutch.API.Infrastructure.Categorisation;
using Clutch.API.Infrastructure.Persistence;
using Clutch.API.Tests.Integration.Accounts;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static Clutch.API.Tests.Integration.Imports.ImportOrderTestSupport;

namespace Clutch.API.Tests.Integration.Categorisation;

/// <summary>Azure SQL reads committed snapshots; these behaviours are checked the same way.</summary>
internal sealed class SnapshotDatabase : IAsyncDisposable
{
    private SnapshotDatabase(string connectionString) =>
        Factory = new SqlServerFixture.TestApiFactory(connectionString);

    public WebApplicationFactory<Program> Factory { get; }

    public static async Task<SnapshotDatabase> CreateAsync(SqlServerFixture fixture)
    {
        var name = $"Categorisation_{Guid.NewGuid():N}";
        await using (var connection = new SqlConnection(fixture.ConnectionString))
        {
            await connection.OpenAsync();
            await using var command = connection.CreateCommand();
            command.CommandText =
                $"CREATE DATABASE [{name}]; ALTER DATABASE [{name}] SET READ_COMMITTED_SNAPSHOT ON;";
            await command.ExecuteNonQueryAsync();
        }

        var database = new SnapshotDatabase(
            new SqlConnectionStringBuilder(fixture.ConnectionString) { InitialCatalog = name }.ConnectionString);
        await using var scope = database.Factory.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.MigrateAsync();
        return database;
    }

    // The database goes with the test container.
    public ValueTask DisposeAsync() => Factory.DisposeAsync();
}

[Collection(SqlServerCollection.Name)]
public sealed class ConcurrencyTests(SqlServerFixture fixture)
{
    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task Requests_do_not_wait_for_a_batch_and_a_manual_allocation_wins()
    {
        await using var database = await SnapshotDatabase.CreateAsync(fixture);
        using var user = await EngineUser.CreateAsync(database.Factory);
        var gym = await user.CategoryAsync("Gym");
        var fun = await user.CategoryAsync("Fun");
        var chosen = await user.SeedRowAsync("Snap Fitness");
        var contested = await user.SeedRowAsync("Snap Fitness");
        var unrelated = await user.SeedRowAsync("Netflix.com");
        await user.AllocateRowsAsync(gym, chosen);
        Task? overlapping = null;
        user.Runner.BeforeBatchCommit = async _ =>
        {
            if (overlapping is not null)
            {
                return;
            }

            // Another row and the page's read complete while the batch transaction is open.
            await user.AllocateRowsAsync(fun, unrelated).WaitAsync(TimeSpan.FromSeconds(10));
            using var summary = await user.Client.GetAsync("/api/budget-review?month=2026-01")
                .WaitAsync(TimeSpan.FromSeconds(10));
            Assert.Equal(HttpStatusCode.OK, summary.StatusCode);
            overlapping = Task.Run(() => user.AllocateRowsAsync(fun, contested));
            await Task.WhenAny(overlapping, Task.Delay(TimeSpan.FromSeconds(1)));
        };

        Assert.Equal("succeeded", (await user.RunAsync())!.Outcome);
        await overlapping!;
        user.Runner.BeforeBatchCommit = null;
        await user.DrainAsync();

        var row = await user.RowAsync(contested);
        Assert.Equal(fun, row.CategoryNodeId);
        Assert.Equal(AllocationSource.Manual, row.AllocationSource);
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task A_newer_run_replaces_one_that_is_training_and_neither_blocks_the_user()
    {
        await using var database = await SnapshotDatabase.CreateAsync(fixture);
        var classifier = new HeldClassifier();
        await using var factory = database.Factory.WithWebHostBuilder(builder =>
            builder.ConfigureTestServices(services =>
                services.AddSingleton<ICategoryClassifier>(classifier)));
        using var user = await EngineUser.CreateAsync(factory);
        var history = await MlHistory.SeedAsync(user);
        await history.TriggerAsync(user);
        await user.QuietAsync();

        var training = Task.Run(() => user.RunAsync(fromSignal: false));
        await classifier.Started.WaitAsync(TimeSpan.FromSeconds(60));
        var waiting = await user.SeedRowAsync("Snap Fitness");
        await user.AllocateRowsAsync(history.Gym, await user.SeedRowAsync("Snap Fitness"))
            .WaitAsync(TimeSpan.FromSeconds(10));
        var newer = await user.RunAsync().WaitAsync(TimeSpan.FromSeconds(30));
        classifier.Release();
        var older = await training;

        Assert.Equal("succeeded", newer!.Outcome);
        Assert.Equal("stopped", older!.Outcome);
        await user.AssertAutomaticAsync(waiting, history.Gym, AutomaticStage.Exact);
    }

    // Research R2, FR-054: a replaced run stops training rather than finishing it, whether the newer
    // run is on this instance or another, which only the lease shows.
    [Theory]
    [Trait("Category", "SqlServer")]
    [InlineData(true)]
    [InlineData(false)]
    public async Task A_replaced_run_stops_its_training(bool sameInstance)
    {
        var classifier = new HeldClassifier();
        await using var factory = fixture.Factory.WithWebHostBuilder(builder =>
            builder.ConfigureTestServices(services =>
                services.AddSingleton<ICategoryClassifier>(classifier)));
        using var user = await EngineUser.CreateAsync(factory);
        var history = await MlHistory.SeedAsync(user);
        await history.TriggerAsync(user);
        await user.QuietAsync();
        var training = Task.Run(() => user.RunAsync(fromSignal: false));
        try
        {
            await classifier.Started.WaitAsync(TimeSpan.FromSeconds(60));
            if (sameInstance)
            {
                await user.AllocateRowsAsync(history.Gym, await user.SeedRowAsync("Snap Fitness"));
                await user.RunAsync().WaitAsync(TimeSpan.FromSeconds(30));
            }
            else
            {
                Guid? elsewhere = Guid.NewGuid();
                await user.QueryAsync(db => db.CategorisationStates
                    .Where(state => state.OwnerUserId == user.UserId)
                    .ExecuteUpdateAsync(setters => setters.SetProperty(state => state.RunId, elsewhere)));
            }

            // The classifier is still held, so only cancelling it can end the run.
            var limit = sameInstance
                ? TimeSpan.FromSeconds(10)
                : CategorisationSettings.LeaseRenewalInterval + TimeSpan.FromSeconds(10);
            Assert.Equal("stopped", (await training.WaitAsync(limit))!.Outcome);
        }
        finally
        {
            classifier.Release();
        }
    }

    // One renewal that fails must not leave the run deaf to being replaced.
    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task A_failed_lease_renewal_is_tried_again()
    {
        var classifier = new HeldClassifier();
        await using var factory = fixture.Factory.WithWebHostBuilder(builder =>
            builder.ConfigureTestServices(services =>
                services.AddSingleton<ICategoryClassifier>(classifier)));
        using var user = await EngineUser.CreateAsync(factory);
        var history = await MlHistory.SeedAsync(user);
        await history.TriggerAsync(user);
        await user.QuietAsync();
        var renewals = 0;
        user.Runner.LeaseRenewalInterval = TimeSpan.FromSeconds(1);
        user.Runner.BeforeLeaseRenewal = () =>
        {
            if (Interlocked.Increment(ref renewals) == 1)
            {
                throw new InvalidOperationException("The database blinked.");
            }
        };
        var training = Task.Run(() => user.RunAsync(fromSignal: false));
        try
        {
            await classifier.Started.WaitAsync(TimeSpan.FromSeconds(60));
            Guid? elsewhere = Guid.NewGuid();
            await user.QueryAsync(db => db.CategorisationStates
                .Where(state => state.OwnerUserId == user.UserId)
                .ExecuteUpdateAsync(setters => setters.SetProperty(state => state.RunId, elsewhere)));

            Assert.Equal("stopped", (await training.WaitAsync(TimeSpan.FromSeconds(15)))!.Outcome);
        }
        finally
        {
            classifier.Release();
        }
    }

    // FR-055, FR-050, FR-061: an overdue run is neither replaced nor in the user's way. Their save stays
    // fast, a newer run waits, and a manual change made while it applies its result wins.
    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task An_overdue_run_completes_while_the_users_saves_stay_fast_and_win()
    {
        await using var database = await SnapshotDatabase.CreateAsync(fixture);
        var classifier = new HeldClassifier();
        await using var factory = database.Factory.WithWebHostBuilder(builder =>
            builder.ConfigureTestServices(services =>
                services.AddSingleton<ICategoryClassifier>(classifier)));
        using var user = await EngineUser.CreateAsync(factory);
        var history = await MlHistory.SeedAsync(user);
        var contested = await user.SeedRowAsync("Zephyr Fitness");
        var unrelated = await user.SeedRowAsync("Netflix.com");
        await history.TriggerAsync(user);
        for (var index = 0; index < CategorisationSettings.OverdueManualActions - 1; index++)
        {
            await user.AllocateRowsAsync(history.Gym, await user.SeedRowAsync($"Extra{index} Fitness"));
        }

        var overdue = Task.Run(() => user.RunAsync(fromSignal: false));
        Task? overlapping = null;
        try
        {
            await classifier.Started.WaitAsync(TimeSpan.FromSeconds(60));
            Assert.True((await user.StateAsync()).RunIsOverdue);

            // The user's own save does no engine work, so it is not held up by the overdue run.
            var watch = Stopwatch.StartNew();
            await user.AllocateRowsAsync(history.Fuel, unrelated);
            Assert.True(watch.Elapsed < TimeSpan.FromMilliseconds(500), $"Saving took {watch.Elapsed}.");

            // A newer run, even from a write path, waits and leaves its work recorded.
            Assert.Null(await user.RunAsync());
            Assert.NotEmpty(await user.WorkItemsAsync());

            user.Runner.BeforeBatchCommit = async _ =>
            {
                if (overlapping is null)
                {
                    overlapping = Task.Run(() => user.AllocateRowsAsync(history.Fuel, contested));
                    await Task.WhenAny(overlapping, Task.Delay(TimeSpan.FromSeconds(1)));
                }
            };
        }
        finally
        {
            classifier.Release();
        }

        RunResult? result;
        try
        {
            result = await overdue;
        }
        finally
        {
            user.Runner.BeforeBatchCommit = null;
        }

        Assert.Equal("succeeded", result!.Outcome);
        Assert.True(result.WasOverdue);
        await overlapping!;
        await user.DrainAsync();

        var row = await user.RowAsync(contested);
        Assert.Equal((history.Fuel, AllocationSource.Manual), (row.CategoryNodeId!.Value, row.AllocationSource!.Value));
        var state = await user.StateAsync();
        Assert.NotNull(state.LastOverdueCompletedAtUtc);
        Assert.Null(state.RunId);
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task A_failing_training_is_retried_then_skipped_until_the_decisions_change()
    {
        var classifier = new HeldClassifier { Broken = true };
        classifier.Release();
        await using var factory = fixture.Factory.WithWebHostBuilder(builder =>
            builder.ConfigureTestServices(services =>
                services.AddSingleton<ICategoryClassifier>(classifier)));
        using var user = await EngineUser.CreateAsync(factory);
        var history = await MlHistory.SeedAsync(user);
        await history.TriggerAsync(user);

        for (var attempt = 1; attempt <= 4; attempt++)
        {
            await user.QuietAsync();
            var result = await user.RunAsync(fromSignal: false);
            Assert.Equal("failed", result!.Outcome);
            Assert.Equal(attempt, (await user.StateAsync()).Stage3FailedAttempts);
        }

        await user.QuietAsync();
        Assert.Null(await user.RunAsync(fromSignal: false));
        await user.AllocateRowsAsync(history.Gym, await user.SeedRowAsync("Coral Fitness"));
        Assert.Equal(0, (await user.StateAsync()).Stage3FailedAttempts);
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task The_worker_of_another_instance_picks_up_the_work()
    {
        await using var database = await SnapshotDatabase.CreateAsync(fixture);
        using var user = await EngineUser.CreateAsync(database.Factory);
        var gym = await user.CategoryAsync("Gym");
        var chosen = await user.SeedRowAsync("Snap Fitness");
        var waiting = await user.SeedRowAsync("Snap Fitness");
        await user.AllocateRowsAsync(gym, chosen);
        var connectionString = await user.QueryAsync(db => Task.FromResult(db.Database.GetConnectionString()!));

        // This host's poll is the only thing that runs the engine here.
        await using var second = new SqlServerFixture.TestApiFactory(connectionString, runWorker: true);
        _ = second.Services;
        var deadline = DateTime.UtcNow.AddSeconds(30);
        while ((await user.RowAsync(waiting)).CategoryNodeId is null && DateTime.UtcNow < deadline)
        {
            await Task.Delay(500);
        }

        await user.AssertAutomaticAsync(waiting, gym, AutomaticStage.Exact);
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task A_confirmed_import_is_categorised()
    {
        using var user = await EngineUser.CreateAsync(fixture);
        var gym = await user.CategoryAsync("Gym");
        await user.AllocateRowsAsync(gym, await user.SeedRowAsync("Snap Fitness", accountId: user.AccountId));
        await user.DrainAsync();
        var account = await Mortgages.MortgageTestSupport.CreateAccountAsync(user.Client, "Savings");

        await ImportAsync(user.Client, account, Csv(("2026-02-01", "Snap Fitness", "-10", "90")));
        Assert.Contains(await user.WorkItemsAsync(), item => item.Kind == CategorisationWorkKind.Account);
        await user.DrainAsync();

        var row = await user.QueryAsync(db => db.Transactions.AsNoTracking()
            .SingleAsync(item => item.AccountId == account));
        Assert.Equal(gym, row.CategoryNodeId);
        Assert.Equal(AutomaticStage.Exact, row.AutomaticStage);
        Assert.Equal("SNAP FITNESS", row.DescriptionKey);
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task The_release_backfill_dates_old_allocations_before_their_user_runs()
    {
        using var user = await EngineUser.CreateAsync(fixture);
        var gym = await user.CategoryAsync("Gym");
        var audited = await user.SeedRowAsync("Snap Fitness");
        var unaudited = await user.SeedRowAsync("Anytime Fitness", gym);
        await user.AllocateRowsAsync(gym, audited);
        var decided = (await user.RowAsync(audited)).AllocationDecidedAtUtc!.Value;
        // As the migration leaves allocations made before release.
        await user.QueryAsync(db => db.Transactions
            .Where(row => row.AccountId == user.AccountId)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(row => row.AllocationDecidedAtUtc, (DateTimeOffset?)null)));
        Assert.Null(await user.RunAsync());

        await user.Factory.Services.GetRequiredService<CategorisationBackfill>().RunAsync(CancellationToken.None);

        var state = await user.StateAsync();
        Assert.Equal(decided, (await user.RowAsync(audited)).AllocationDecidedAtUtc!.Value, TimeSpan.FromSeconds(1));
        Assert.Equal(state.LastSignalChangeAtUtc, (await user.RowAsync(unaudited)).AllocationDecidedAtUtc);
        Assert.NotNull(await user.RunAsync());
    }

    internal sealed class HeldClassifier : ICategoryClassifier
    {
        private readonly MlNetCategoryClassifier _inner = new();
        private TaskCompletionSource _started = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private readonly ManualResetEventSlim _gate = new();

        public bool Broken { get; init; }

        public Task Started => _started.Task;

        public int FormatVersion => _inner.FormatVersion;

        public void Release() => _gate.Set();

        /// <summary>Holds the next training again, and re-arms <see cref="Started"/>.</summary>
        public void Hold()
        {
            _started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            _gate.Reset();
        }

        public byte[] Train(IReadOnlyList<TrainingExample> examples, CancellationToken cancellationToken)
        {
            _started.TrySetResult();
            _gate.Wait(TimeSpan.FromSeconds(60), cancellationToken);
            return Broken
                ? throw new InvalidOperationException("Training failed.")
                : _inner.Train(examples, cancellationToken);
        }

        public ICategoryModel Load(byte[] model) => _inner.Load(model);
    }
}

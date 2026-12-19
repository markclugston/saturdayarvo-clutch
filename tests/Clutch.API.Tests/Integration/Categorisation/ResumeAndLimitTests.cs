using System.Diagnostics.Metrics;
using Clutch.API.Application.Categorisation;
using Clutch.API.Domain.Categorisation;
using Clutch.API.Domain.Transactions;
using Clutch.API.Infrastructure.Categorisation;
using Clutch.API.Tests.Integration.Accounts;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Clutch.API.Tests.Integration.Categorisation;

[Collection(SqlServerCollection.Name)]
public sealed class ResumeAndLimitTests(SqlServerFixture fixture)
{
    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task An_interrupted_bulk_item_resumes_after_its_last_committed_batch()
    {
        using var user = await EngineUser.CreateAsync(fixture);
        var gym = await user.CategoryAsync("Gym");
        var chosen = await user.SeedRowAsync("Snap Fitness", date: new DateOnly(2026, 6, 1));
        await user.QueryAsync(async db =>
        {
            for (var index = 0; index < 700; index++)
            {
                Assert.True(Transaction.TryCreate(
                    user.AccountId, new DateOnly(2025, 1, 1).AddDays(index / 3), "Snap Fitness", 10m,
                    TransactionDirection.Outgoing, null, index % 3 + 1, DateTimeOffset.UtcNow, out var row));
                db.Transactions.Add(row!);
            }

            return await db.SaveChangesAsync();
        });
        await user.AllocateRowsAsync(gym, chosen);
        await user.QueryAsync(async db =>
        {
            await db.CategorisationWorkItems.Where(item => item.OwnerUserId == user.UserId).ExecuteDeleteAsync();
            db.CategorisationWorkItems.Add(CategorisationWorkItem.ForAll(user.UserId, DateTimeOffset.UtcNow));
            return await db.SaveChangesAsync();
        });
        var batches = 0;
        user.Runner.BeforeBatchCommit = _ => ++batches == 2
            ? throw new InvalidOperationException("Interrupted.")
            : Task.CompletedTask;
        try
        {
            Assert.Equal("failed", (await user.RunAsync())!.Outcome);
        }
        finally
        {
            user.Runner.BeforeBatchCommit = null;
        }

        var item = Assert.Single(await user.WorkItemsAsync());
        Assert.NotNull(item.ResumeAfterId);
        Assert.Equal(500, await AutomaticAsync());

        await user.QueryAsync(db => db.CategorisationWorkItems
            .Where(work => work.OwnerUserId == user.UserId)
            .ExecuteUpdateAsync(setters => setters.SetProperty(work => work.RetryNotBeforeUtc, (DateTimeOffset?)null)));
        await user.DrainAsync();

        Assert.Equal(700, await AutomaticAsync());
        Assert.Empty(await user.WorkItemsAsync());

        Task<int> AutomaticAsync() => user.QueryAsync(db => db.Transactions.CountAsync(row =>
            row.AccountId == user.AccountId && row.AllocationSource == AllocationSource.Automatic));
    }

    // SC-010, FR-062: whichever batch is interrupted, including the last, what committed stays, the
    // rest resumes, a manual decision made meanwhile is kept and every row ends categorised once.
    [Theory]
    [Trait("Category", "SqlServer")]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public async Task An_all_run_interrupted_at_any_batch_resumes_without_losing_or_overwriting(int failing)
    {
        using var user = await EngineUser.CreateAsync(fixture);
        var gym = await user.CategoryAsync("Gym");
        var chosen = await user.SeedRowAsync("Snap Fitness", date: new DateOnly(2027, 6, 1));
        var seeded = await SeedManyAsync(user, "Snap Fitness", 1200);
        await user.AllocateRowsAsync(gym, chosen);
        await ReplaceWorkWithAllAsync(user);
        var batches = 0;
        user.Runner.BeforeBatchCommit = _ => ++batches == failing
            ? throw new InvalidOperationException("Interrupted.")
            : Task.CompletedTask;
        try
        {
            Assert.Equal("failed", (await user.RunAsync())!.Outcome);
        }
        finally
        {
            user.Runner.BeforeBatchCommit = null;
        }

        // Each committed batch is whole; the failed one left nothing.
        Assert.Equal((failing - 1) * CategorisationSettings.BatchSize, await CountAsync(AllocationSource.Automatic));
        Assert.Single(await user.WorkItemsAsync());

        // The user decides a row the interrupted run has not reached: the oldest, as runs go newest first.
        var decided = seeded[0];
        await user.QueryAsync(async db =>
        {
            var row = await db.Transactions.SingleAsync(item => item.Id == decided);
            row.AllocateManually(gym, DateTimeOffset.UtcNow);
            return await db.SaveChangesAsync();
        });
        await ClearRetryAsync(user);
        await user.DrainAsync();

        Assert.Equal(seeded.Count - 1, await CountAsync(AllocationSource.Automatic));
        Assert.Equal(2, await CountAsync(AllocationSource.Manual));
        Assert.Equal(seeded.Count + 1, await user.QueryAsync(db =>
            db.Transactions.CountAsync(row => row.AccountId == user.AccountId && row.CategoryNodeId == gym)));
        Assert.Equal(AllocationSource.Manual, (await user.RowAsync(decided)).AllocationSource);
        Assert.Empty(await user.WorkItemsAsync());

        Task<int> CountAsync(AllocationSource source) => user.QueryAsync(db => db.Transactions.CountAsync(row =>
            row.AccountId == user.AccountId && row.AllocationSource == source));
    }

    // SC-010: stage 3 has no resume point, so an interrupted scoring run starts again from the newest
    // and leaves every row scored once; manual decisions are untouched.
    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task A_stage_3_run_interrupted_while_scoring_scores_everything_on_the_next_run()
    {
        using var user = await EngineUser.CreateAsync(fixture);
        var history = await MlHistory.SeedAsync(user);
        var seeded = await SeedManyAsync(user, "Zephyr Fitness", 600);
        await history.TriggerAsync(user);
        await user.DrainAsync();
        var manual = await CountAsync(AllocationSource.Manual);
        await user.QuietAsync();
        var batches = 0;
        user.Runner.BeforeBatchCommit = _ => ++batches == 2
            ? throw new InvalidOperationException("Interrupted.")
            : Task.CompletedTask;
        try
        {
            Assert.Equal("failed", (await user.RunAsync(fromSignal: false))!.Outcome);
        }
        finally
        {
            user.Runner.BeforeBatchCommit = null;
        }

        Assert.Equal(CategorisationSettings.BatchSize, await CountMlAsync());
        var state = await user.StateAsync();
        Assert.NotEqual(state.SignalsRevision, state.MlSignalsRevision);

        await user.SettleAsync();

        Assert.Equal(seeded.Count, await CountMlAsync());
        Assert.Equal(manual, await CountAsync(AllocationSource.Manual));
        state = await user.StateAsync();
        Assert.Equal(state.SignalsRevision, state.MlSignalsRevision);

        Task<int> CountAsync(AllocationSource source) => user.QueryAsync(db => db.Transactions.CountAsync(row =>
            row.AccountId == user.AccountId && row.AllocationSource == source));

        Task<int> CountMlAsync() => user.QueryAsync(db => db.Transactions.CountAsync(row =>
            seeded.Contains(row.Id) && row.AutomaticStage == AutomaticStage.Ml && row.CategoryNodeId == history.Gym));
    }

    // Unallocated rows inserted in one round trip, oldest first; seeded rows record no work.
    private static Task<List<Guid>> SeedManyAsync(EngineUser user, string description, int count) =>
        user.QueryAsync(async db =>
        {
            var rows = new List<Transaction>(count);
            for (var index = 0; index < count; index++)
            {
                Assert.True(Transaction.TryCreate(
                    user.AccountId, new DateOnly(2024, 1, 1).AddDays(index / 3), description, 20m,
                    TransactionDirection.Outgoing, null, index % 3 + 1, DateTimeOffset.UtcNow, out var row));
                rows.Add(row!);
            }

            db.Transactions.AddRange(rows);
            await db.SaveChangesAsync();
            return rows.Select(row => row.Id).ToList();
        });

    private static Task<int> ReplaceWorkWithAllAsync(EngineUser user) =>
        user.QueryAsync(async db =>
        {
            await db.CategorisationWorkItems.Where(item => item.OwnerUserId == user.UserId).ExecuteDeleteAsync();
            db.CategorisationWorkItems.Add(CategorisationWorkItem.ForAll(user.UserId, DateTimeOffset.UtcNow));
            return await db.SaveChangesAsync();
        });

    private static Task<int> ClearRetryAsync(EngineUser user) =>
        user.QueryAsync(db => db.CategorisationWorkItems
            .Where(work => work.OwnerUserId == user.UserId)
            .ExecuteUpdateAsync(setters => setters.SetProperty(work => work.RetryNotBeforeUtc, (DateTimeOffset?)null)));

    // FR-063, FR-066: an instance on the previous code can write rows after the start-up backfill.
    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task A_row_written_without_keys_after_the_backfill_is_filled_when_its_user_next_runs()
    {
        using var user = await EngineUser.CreateAsync(fixture);
        var gym = await user.CategoryAsync("Gym");
        await user.Factory.Services.GetRequiredService<CategorisationBackfill>().RunAsync(CancellationToken.None);
        var late = await SeedWithoutKeysAsync(user, "Snap Fitness");
        await user.AllocateRowsAsync(gym, await user.SeedRowAsync("Snap Fitness"));

        await user.RunAsync();
        await user.DrainAsync();

        await user.AssertAutomaticAsync(late, gym, AutomaticStage.Exact);
    }

    // FR-063, FR-066: a row with no source holds the run until it is filled, keys or not.
    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task An_unsourced_allocation_written_after_the_backfill_is_filled_when_its_user_next_runs()
    {
        using var user = await EngineUser.CreateAsync(fixture);
        var gym = await user.CategoryAsync("Gym");
        await user.Factory.Services.GetRequiredService<CategorisationBackfill>().RunAsync(CancellationToken.None);
        var old = await user.SeedRowAsync("Snap Fitness");
        await AllocateAsOldInstanceAsync(user, old, gym);
        await user.AllocateRowsAsync(gym, await user.SeedRowAsync("Snap Fitness"));

        await user.RunAsync();

        Assert.Equal(AllocationSource.Manual, (await user.RowAsync(old)).AllocationSource);
    }

    // FR-002: written while a run is going, after the run checked for such rows.
    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task A_run_never_overwrites_an_allocation_with_no_source()
    {
        using var user = await EngineUser.CreateAsync(fixture);
        var gym = await user.CategoryAsync("Gym");
        var fun = await user.CategoryAsync("Fun");
        var chosen = await user.SeedRowAsync("Snap Fitness", date: new DateOnly(2027, 6, 1));
        var seeded = await SeedManyAsync(user, "Snap Fitness", 600);
        await user.AllocateRowsAsync(gym, chosen);
        await ReplaceWorkWithAllAsync(user);
        // The oldest row is in the second batch.
        var written = false;
        user.Runner.BeforeBatchCommit = async _ =>
        {
            if (!written)
            {
                written = true;
                await AllocateAsOldInstanceAsync(user, seeded[0], fun);
            }
        };
        try
        {
            Assert.Equal("succeeded", (await user.RunAsync())!.Outcome);
        }
        finally
        {
            user.Runner.BeforeBatchCommit = null;
        }

        var row = await user.RowAsync(seeded[0]);
        Assert.Equal(fun, row.CategoryNodeId);
        Assert.Null(row.AllocationSource);
    }

    private static Task<int> AllocateAsOldInstanceAsync(EngineUser user, Guid transactionId, Guid categoryId)
    {
        Guid? category = categoryId;
        return user.QueryAsync(db => db.Transactions
            .Where(row => row.Id == transactionId)
            .ExecuteUpdateAsync(setters => setters.SetProperty(row => row.CategoryNodeId, category)));
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task A_later_backfill_records_work_for_the_rows_it_keys()
    {
        using var user = await EngineUser.CreateAsync(fixture);
        var gym = await user.CategoryAsync("Gym");
        await user.AllocateRowsAsync(gym, await user.SeedRowAsync("Snap Fitness"));
        await user.DrainAsync();
        var late = await SeedWithoutKeysAsync(user, "Snap Fitness");

        await user.Factory.Services.GetRequiredService<CategorisationBackfill>().RunAsync(CancellationToken.None);
        await user.DrainAsync();

        await user.AssertAutomaticAsync(late, gym, AutomaticStage.Exact);
    }

    // FR-002, FR-063: an instance on the previous code records an allocation with no source, which
    // is still the user's own decision.
    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task An_allocation_written_with_no_source_is_taken_as_the_users_own()
    {
        using var user = await EngineUser.CreateAsync(fixture);
        var gym = await user.CategoryAsync("Gym");
        var fun = await user.CategoryAsync("Fun");
        await user.AllocateRowsAsync(fun, await user.SeedRowAsync("Snap Fitness"));
        var old = await user.SeedRowAsync("Snap Fitness");
        Guid? chosen = gym;
        await user.QueryAsync(db => db.Transactions
            .Where(row => row.Id == old)
            .ExecuteUpdateAsync(setters => setters.SetProperty(row => row.CategoryNodeId, chosen)));
        var before = (await user.StateAsync()).SignalsRevision;

        await user.Factory.Services.GetRequiredService<CategorisationBackfill>().RunAsync(CancellationToken.None);
        await user.SettleAsync();

        var row = await user.RowAsync(old);
        Assert.Equal((gym, AllocationSource.Manual), (row.CategoryNodeId!.Value, row.AllocationSource!.Value));
        Assert.NotNull(row.AllocationDecidedAtUtc);
        Assert.True((await user.StateAsync()).SignalsRevision > before);
    }

    // A live run may already have read its last batch, so its All item does not cover later rows.
    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task Rows_keyed_while_a_run_holds_an_all_item_get_their_own()
    {
        using var user = await EngineUser.CreateAsync(fixture);
        var gym = await user.CategoryAsync("Gym");
        await user.AllocateRowsAsync(gym, await user.SeedRowAsync("Snap Fitness"));
        await user.DrainAsync();
        await ReplaceWorkWithAllAsync(user);
        Guid? run = Guid.NewGuid();
        long? taken = long.MaxValue;
        DateTimeOffset? expiry = DateTimeOffset.UtcNow.AddMinutes(1);
        await user.QueryAsync(db => db.CategorisationStates
            .Where(state => state.OwnerUserId == user.UserId)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(state => state.RunId, run)
                .SetProperty(state => state.RunWorkItemId, taken)
                .SetProperty(state => state.RunLeaseExpiresAtUtc, expiry)));
        await SeedWithoutKeysAsync(user, "Snap Fitness");

        await user.Factory.Services.GetRequiredService<CategorisationBackfill>()
            .FillOwnerAsync(user.UserId, CancellationToken.None);

        Assert.Equal(2, (await user.WorkItemsAsync()).Count(item => item.Kind == CategorisationWorkKind.All));
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task One_fill_runs_at_a_time_for_a_user()
    {
        using var user = await EngineUser.CreateAsync(fixture);
        await user.AllocateRowsAsync(await user.CategoryAsync("Gym"), await user.SeedRowAsync("Snap Fitness"));
        await user.DrainAsync();
        await SeedWithoutKeysAsync(user, "Snap Fitness");
        var backfill = user.Factory.Services.GetRequiredService<CategorisationBackfill>();

        await Task.WhenAll(
            backfill.FillOwnerAsync(user.UserId, CancellationToken.None),
            backfill.FillOwnerAsync(user.UserId, CancellationToken.None));

        Assert.Single(await user.WorkItemsAsync(), item => item.Kind == CategorisationWorkKind.All);
    }

    // FR-035: a request to score made while a stage 3 run is applying is not erased by its end.
    [Theory]
    [Trait("Category", "SqlServer")]
    [InlineData(0, true)]
    [InlineData(1, false)]
    public async Task Scoring_requested_during_a_stage_3_run_is_still_pending_afterwards(
        int failedAttempts, bool pending)
    {
        using var user = await EngineUser.CreateAsync(fixture);
        var history = await MlHistory.SeedAsync(user);
        await user.SeedRowAsync("Zephyr Fitness");
        await history.TriggerAsync(user);
        await user.DrainAsync();
        await user.QuietAsync();
        var requested = false;
        user.Runner.BeforeBatchCommit = async _ =>
        {
            if (requested)
            {
                return;
            }

            // As a delete that removes a merchant name leaves it.
            requested = true;
            await user.QueryAsync(async db =>
            {
                var item = CategorisationWorkItem.ForKeys(
                    user.UserId, TransactionDirection.Outgoing, "NOTHING", "NOTHING", DateTimeOffset.UtcNow);
                db.CategorisationWorkItems.Add(item);
                db.Entry(item).Property(work => work.FailedAttempts).CurrentValue = failedAttempts;
                return await db.SaveChangesAsync();
            });
        };
        try
        {
            Assert.Equal("succeeded", (await user.RunAsync(fromSignal: false))!.Outcome);
        }
        finally
        {
            user.Runner.BeforeBatchCommit = null;
        }

        Assert.True(requested);
        Assert.Equal(pending, (await user.StateAsync()).ScoringPending);
    }

    // As an instance on the previous code leaves a row: no keys and no rule version.
    private static async Task<Guid> SeedWithoutKeysAsync(EngineUser user, string description)
    {
        var id = await user.SeedRowAsync(description);
        await user.QueryAsync(db => db.Transactions
            .Where(row => row.Id == id)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(row => row.DescriptionKey, (string?)null)
                .SetProperty(row => row.MerchantKey, (string?)null)
                .SetProperty(row => row.MerchantRulesVersion, 0)));
        return id;
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task Changes_left_unannounced_by_a_stopped_run_are_announced_by_the_next()
    {
        using var user = await EngineUser.CreateAsync(fixture);
        var gym = await user.CategoryAsync("Gym");
        await user.AllocateRowsAsync(gym, await user.SeedRowAsync("Snap Fitness"));
        await user.DrainAsync();
        var before = (await user.StateAsync()).ViewRevision;
        await user.QueryAsync(db => db.CategorisationStates
            .Where(state => state.OwnerUserId == user.UserId)
            .ExecuteUpdateAsync(setters => setters.SetProperty(state => state.ViewChangesPending, true)));

        Assert.Null(await user.RunAsync(fromSignal: false));

        Assert.Equal(before + 1, (await user.StateAsync()).ViewRevision);
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task A_due_stage_3_replaces_a_live_run_that_has_none()
    {
        using var user = await EngineUser.CreateAsync(fixture);
        var gym = await user.CategoryAsync("Gym");
        await user.AllocateRowsAsync(gym, await user.SeedRowAsync("Snap Fitness"));
        await user.QuietAsync();
        Guid? run = Guid.NewGuid();
        long? newest = long.MaxValue;
        DateTimeOffset? expiry = DateTimeOffset.UtcNow.AddMinutes(1);
        await user.QueryAsync(db => db.CategorisationStates
            .Where(state => state.OwnerUserId == user.UserId)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(state => state.RunId, run)
                .SetProperty(state => state.RunWorkItemId, newest)
                .SetProperty(state => state.RunLeaseExpiresAtUtc, expiry)));

        Assert.Equal("succeeded", (await user.RunAsync(fromSignal: false))!.Outcome);
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task Training_renews_its_lease_and_full_slots_never_delay_matching()
    {
        var classifier = new ConcurrencyTests.HeldClassifier();
        await using var factory = fixture.Factory.WithWebHostBuilder(builder =>
            builder.ConfigureTestServices(services => services.AddSingleton<ICategoryClassifier>(classifier)));
        var trainers = new List<EngineUser>();
        var runs = new List<Task<RunResult?>>();
        for (var index = 0; index < CategorisationSettings.MaximumConcurrentBackgroundRuns; index++)
        {
            var trainer = await EngineUser.CreateAsync(factory);
            var history = await MlHistory.SeedAsync(trainer);
            await history.TriggerAsync(trainer);
            await trainer.QuietAsync();
            trainers.Add(trainer);
        }

        using var user = await EngineUser.CreateAsync(factory);
        try
        {
            runs.AddRange(trainers.Select(trainer => Task.Run(() => trainer.RunAsync(fromSignal: false))));
            await classifier.Started.WaitAsync(TimeSpan.FromSeconds(60));
            var leased = (await trainers[0].StateAsync()).RunLeaseExpiresAtUtc;
            await Task.Delay(CategorisationSettings.LeaseRenewalInterval + TimeSpan.FromSeconds(3));
            Assert.True((await trainers[0].StateAsync()).RunLeaseExpiresAtUtc > leased);

            var gym = await user.CategoryAsync("Gym");
            var waiting = await user.SeedRowAsync("Snap Fitness");
            await user.AllocateRowsAsync(gym, await user.SeedRowAsync("Snap Fitness"));
            await user.RunAsync().WaitAsync(TimeSpan.FromSeconds(5));
            await user.AssertAutomaticAsync(waiting, gym, AutomaticStage.Exact);
        }
        finally
        {
            classifier.Release();
            await Task.WhenAll(runs);
            trainers.ForEach(trainer => trainer.Dispose());
        }
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task Decisions_that_predict_nothing_leave_a_model_that_allocates_nothing_unsure()
    {
        using var user = await EngineUser.CreateAsync(fixture);
        var first = await user.CategoryAsync("First");
        var second = await user.CategoryAsync("Second");
        var random = new Random(7);
        var last = Guid.Empty;
        for (var index = 0; index < 60; index++)
        {
            var name = string.Concat(Enumerable.Range(0, 8).Select(_ => (char)('A' + random.Next(26))));
            last = await user.SeedRowAsync(name, index % 2 == 0 ? first : second);
        }

        var waiting = await user.SeedRowAsync("Zzyzx");
        await user.AllocateRowsAsync(first, await user.SeedRowAsync("Qwerty"));

        await user.SettleAsync();

        await user.AssertUnallocatedAsync(waiting);
        // 078 FR-015: the model is kept whatever its precision; its 90% threshold is the only gate.
        var stored = await user.QueryAsync(db => db.CategorisationModels
            .AsNoTracking()
            .SingleAsync(model => model.OwnerUserId == user.UserId));
        Assert.True(stored.CrossCheckedPrecision < 0.97m, $"{stored.CrossCheckedPrecision}");
        Assert.NotEqual(Guid.Empty, last);
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task Training_abstentions_and_failed_batches_are_measured_and_logged_without_financial_data()
    {
        var log = new CapturedLog();
        await using var factory = fixture.Factory.WithWebHostBuilder(builder =>
            builder.ConfigureTestServices(services => services.AddSingleton<ILoggerProvider>(log)));
        using var user = await EngineUser.CreateAsync(factory);
        var history = await MlHistory.SeedAsync(user);
        await history.TriggerAsync(user);
        var other = await user.CategoryAsync("Other");
        await user.AllocateRowsAsync(other, await user.SeedRowAsync("Secret Payee"));
        await user.AllocateRowsAsync(history.Gym, await user.SeedRowAsync("Secret Payee"));
        await user.SeedRowAsync("Secret Payee");
        // Nothing like it in the history, so step 3 is not confident enough and abstains.
        await user.SeedRowAsync("Qqqq Wwww Eeee");
        var names = new HashSet<string>(StringComparer.Ordinal);
        using var listener = new MeterListener
        {
            InstrumentPublished = (instrument, meters) =>
            {
                if (instrument.Meter.Name == CategorisationMetrics.MeterName)
                {
                    meters.EnableMeasurementEvents(instrument);
                }
            },
        };
        listener.SetMeasurementEventCallback<long>((instrument, _, _, _) => Add(instrument));
        listener.SetMeasurementEventCallback<int>((instrument, _, _, _) => Add(instrument));
        listener.SetMeasurementEventCallback<double>((instrument, _, _, _) => Add(instrument));
        listener.Start();

        user.Runner.BeforeBatchCommit = _ => throw new InvalidOperationException("Broken batch.");
        await user.RunAsync();
        user.Runner.BeforeBatchCommit = null;
        await user.QueryAsync(db => db.CategorisationWorkItems
            .Where(item => item.OwnerUserId == user.UserId)
            .ExecuteUpdateAsync(setters => setters.SetProperty(item => item.RetryNotBeforeUtc, (DateTimeOffset?)null)));
        await user.SettleAsync();
        var worker = ActivatorUtilities.CreateInstance<CategorisationWorker>(factory.Services);
        await worker.PollOnceAsync(CancellationToken.None);
        listener.RecordObservableInstruments();
        listener.Dispose();

        foreach (var name in new[] { "abstentions", "training.duration", "batches.failed", "runs.failed", "pending_users" })
        {
            Assert.True(
                names.Any(item => item.EndsWith(name, StringComparison.Ordinal)),
                $"{name} was not recorded; saw {string.Join(", ", names)}.");
        }

        Assert.Contains(log.Messages, message => message.Contains("Categorisation run", StringComparison.Ordinal));
        Assert.DoesNotContain(log.Messages, message => message.Contains("Secret Payee", StringComparison.OrdinalIgnoreCase));

        void Add(Instrument instrument)
        {
            lock (names)
            {
                names.Add(instrument.Name);
            }
        }
    }

    // Application logs only: the database layer's command logging is configured elsewhere.
    private sealed class CapturedLog : ILoggerProvider
    {
        private readonly List<string> _messages = [];

        public IReadOnlyList<string> Messages
        {
            get
            {
                lock (_messages)
                {
                    return [.. _messages];
                }
            }
        }

        public ILogger CreateLogger(string categoryName) => new Logger(this, categoryName);

        public void Dispose()
        {
        }

        private sealed class Logger(CapturedLog log, string category) : ILogger
        {
            public IDisposable? BeginScope<TState>(TState state)
                where TState : notnull => null;

            public bool IsEnabled(LogLevel logLevel) =>
                category.StartsWith("Clutch.", StringComparison.Ordinal);

            public void Log<TState>(
                LogLevel logLevel,
                EventId eventId,
                TState state,
                Exception? exception,
                Func<TState, Exception?, string> formatter)
            {
                if (IsEnabled(logLevel))
                {
                    lock (log._messages)
                    {
                        log._messages.Add(formatter(state, exception) + exception);
                    }
                }
            }
        }
    }
}

using System.Diagnostics.Metrics;
using System.Net;
using Clutch.API.Application.Categorisation;
using Clutch.API.Domain.Categorisation;
using Clutch.API.Domain.Transactions;
using Clutch.API.Tests.Integration.Accounts;
using Microsoft.EntityFrameworkCore;

namespace Clutch.API.Tests.Integration.Categorisation;

[Collection(SqlServerCollection.Name)]
public sealed class RunLeaseTests(SqlServerFixture fixture)
{
    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task A_live_lease_is_respected_and_an_expired_one_is_taken()
    {
        using var user = await EngineUser.CreateAsync(fixture);
        using var other = await EngineUser.CreateAsync(fixture);
        var gym = await user.CategoryAsync("Gym");
        var chosen = await user.SeedRowAsync("Snap Fitness");
        var waiting = await user.SeedRowAsync("Snap Fitness");
        await user.AllocateRowsAsync(gym, chosen);
        await HoldLeaseAsync(user, TimeSpan.FromMinutes(1));

        Assert.Null(await user.RunAsync(fromSignal: false));
        await user.AssertUnallocatedAsync(waiting);
        // Another user never waits on it.
        var otherGym = await other.CategoryAsync("Gym");
        await other.AllocateRowsAsync(otherGym, await other.SeedRowAsync("Snap Fitness"));
        Assert.Equal("succeeded", (await other.RunAsync())!.Outcome);

        await HoldLeaseAsync(user, TimeSpan.FromMinutes(-1));
        Assert.Equal("succeeded", (await user.RunAsync(fromSignal: false))!.Outcome);
        await user.AssertAutomaticAsync(waiting, gym, AutomaticStage.Exact);
        Assert.Null((await user.StateAsync()).RunId);
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task A_replaced_run_saves_nothing_more_and_stops()
    {
        using var user = await EngineUser.CreateAsync(fixture);
        var gym = await user.CategoryAsync("Gym");
        var chosen = await user.SeedRowAsync("Snap Fitness");
        var waiting = await user.SeedRowAsync("Snap Fitness");
        await user.AllocateRowsAsync(gym, chosen);
        var runner = user.Runner;
        // A newer run takes the lease after this batch: the next commit of this one must fail.
        var batches = 0;
        runner.BeforeBatchCommit = _ => ++batches == 1
            ? throw new InvalidOperationException("Stop before the first commit.")
            : Task.CompletedTask;
        try
        {
            Assert.Equal("failed", (await user.RunAsync())!.Outcome);
        }
        finally
        {
            runner.BeforeBatchCommit = null;
        }

        await user.AssertUnallocatedAsync(waiting);
        Assert.Equal(1, Assert.Single(await user.WorkItemsAsync()).FailedAttempts);
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task A_batch_that_keeps_failing_is_retried_three_times_then_skipped()
    {
        using var user = await EngineUser.CreateAsync(fixture);
        var gym = await user.CategoryAsync("Gym");
        var chosen = await user.SeedRowAsync("Snap Fitness");
        var waiting = await user.SeedRowAsync("Snap Fitness");
        await user.AllocateRowsAsync(gym, chosen);
        var runner = user.Runner;
        runner.BeforeBatchCommit = _ => throw new InvalidOperationException("Broken batch.");
        try
        {
            for (var attempt = 1; attempt <= 4; attempt++)
            {
                var result = await user.RunAsync();
                Assert.Equal("failed", result!.Outcome);
                Assert.Equal(attempt, Assert.Single(await user.WorkItemsAsync()).FailedAttempts);
                // Not before its retry time, whoever asks.
                Assert.Null(await user.RunAsync(fromSignal: false));
                await user.QueryAsync(db => db.CategorisationWorkItems
                    .Where(item => item.OwnerUserId == user.UserId)
                    .ExecuteUpdateAsync(setters => setters
                        .SetProperty(item => item.RetryNotBeforeUtc, (DateTimeOffset?)null)));
            }
        }
        finally
        {
            runner.BeforeBatchCommit = null;
        }

        Assert.Equal("succeeded", (await user.RunAsync())!.Outcome);
        Assert.Empty(await user.WorkItemsAsync());
        await user.AssertUnallocatedAsync(waiting);
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task A_manual_allocation_during_a_batch_wins_and_completes_without_an_error()
    {
        using var user = await EngineUser.CreateAsync(fixture);
        var gym = await user.CategoryAsync("Gym");
        var fun = await user.CategoryAsync("Fun");
        var chosen = await user.SeedRowAsync("Snap Fitness");
        var contested = await user.SeedRowAsync("Snap Fitness");
        await user.AllocateRowsAsync(gym, chosen);
        var runner = user.Runner;
        Task? manual = null;
        runner.BeforeBatchCommit = async _ =>
        {
            if (manual is null)
            {
                // Starts while the batch holds its rows; it completes once the batch commits.
                manual = Task.Run(() => user.AllocateRowsAsync(fun, contested));
                await Task.WhenAny(manual, Task.Delay(TimeSpan.FromSeconds(1)));
            }
        };
        try
        {
            await user.RunAsync();
            await manual!;
        }
        finally
        {
            runner.BeforeBatchCommit = null;
        }

        await user.DrainAsync();
        var row = await user.RowAsync(contested);
        Assert.Equal((fun, AllocationSource.Manual), (row.CategoryNodeId!.Value, row.AllocationSource!.Value));
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task Runs_record_their_metrics_with_no_user_or_financial_tags()
    {
        using var user = await EngineUser.CreateAsync(fixture);
        var gym = await user.CategoryAsync("Gym");
        var chosen = await user.SeedRowAsync("Snap Fitness");
        await user.SeedRowAsync("Snap Fitness");
        await user.AllocateRowsAsync(gym, chosen);
        var measurements = new List<(string Name, double Value, string Tags)>();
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
        listener.SetMeasurementEventCallback<long>((instrument, value, tags, _) =>
            Add(instrument, value, tags.ToArray()));
        listener.SetMeasurementEventCallback<double>((instrument, value, tags, _) =>
            Add(instrument, value, tags.ToArray()));
        listener.Start();

        await user.RunAsync();
        listener.Dispose();

        lock (measurements)
        {
            Assert.Single(measurements, item => item.Name.EndsWith("runs.started", StringComparison.Ordinal));
            Assert.Single(measurements, item => item.Name.EndsWith("runs.duration", StringComparison.Ordinal));
            Assert.Single(measurements, item => item.Name.EndsWith(".changes", StringComparison.Ordinal));
            Assert.DoesNotContain(measurements, item => item.Name.EndsWith("runs.failed", StringComparison.Ordinal));
            Assert.All(measurements, item =>
            {
                Assert.DoesNotContain(user.UserId, item.Tags, StringComparison.OrdinalIgnoreCase);
                Assert.DoesNotContain("Snap", item.Tags, StringComparison.OrdinalIgnoreCase);
                Assert.DoesNotContain("Gym", item.Tags, StringComparison.OrdinalIgnoreCase);
            });
        }

        void Add<T>(Instrument instrument, T value, KeyValuePair<string, object?>[] tags)
        {
            lock (measurements)
            {
                measurements.Add((
                    instrument.Name,
                    Convert.ToDouble(value, System.Globalization.CultureInfo.InvariantCulture),
                    string.Join(",", tags.Select(tag => $"{tag.Key}={tag.Value}"))));
            }
        }
    }

    private static Task<int> HoldLeaseAsync(EngineUser user, TimeSpan remaining)
    {
        Guid? run = Guid.NewGuid();
        DateTimeOffset? expiry = DateTimeOffset.UtcNow + remaining;
        long? newest = long.MaxValue;
        return user.QueryAsync(db => db.CategorisationStates
            .Where(state => state.OwnerUserId == user.UserId)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(state => state.RunId, run)
                .SetProperty(state => state.RunWorkItemId, newest)
                .SetProperty(state => state.RunLeaseExpiresAtUtc, expiry)));
    }
}

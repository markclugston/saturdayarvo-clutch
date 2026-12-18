using System.Diagnostics.Metrics;
using System.Net;
using System.Net.Http.Json;
using Clutch.API.Application.Categorisation;
using Clutch.API.Domain.Categorisation;
using Clutch.API.Domain.Transactions;
using Clutch.API.Infrastructure.Categorisation;
using Clutch.API.Tests.Integration.Accounts;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static Clutch.API.Tests.Integration.Mortgages.MortgageTestSupport;

namespace Clutch.API.Tests.Integration.Categorisation;

[Collection(SqlServerCollection.Name)]
public sealed class RelearnTests(SqlServerFixture fixture)
{
    private static Task<RelearnStatus> StartAsync(EngineUser user) =>
        RunScoped(user, service => service.StartAsync(user.UserId, CancellationToken.None))!;

    private static async Task<T> RunScoped<T>(EngineUser user, Func<RelearnService, Task<T>> action)
    {
        await using var scope = user.Factory.Services.CreateAsyncScope();
        return await action(scope.ServiceProvider.GetRequiredService<RelearnService>());
    }

    private static Task<RelearnStatus?> StatusAsync(EngineUser user) =>
        RunScoped(user, service => service.GetAsync(user.UserId, CancellationToken.None));

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task A_relearn_retrains_and_reallocates_every_automatic_row_and_leaves_manual_rows()
    {
        using var user = await EngineUser.CreateAsync(fixture);
        var history = await MlHistory.SeedAsync(user);
        var gymRow = await user.SeedRowAsync("Zephyr Fitness");
        await history.TriggerAsync(user);
        await user.SettleAsync();
        await user.AssertAutomaticAsync(gymRow, history.Gym, AutomaticStage.Ml);
        var manual = await user.RowAsync(history.Last);

        var started = await StartAsync(user);
        Assert.Equal("Waiting", started.State);
        await user.DrainAsync();

        var status = await StatusAsync(user);
        Assert.NotNull(status);
        Assert.Equal(started.RelearnId, status.RelearnId);
        Assert.Equal("Completed", status.State);
        Assert.Equal(status.Total, status.Done);
        Assert.True(status.Total > 0);
        Assert.NotNull(status.EndedAtUtc);
        Assert.False(status.MlSkipped);
        var state = await user.StateAsync();
        Assert.False(state.RunIsRelearn);
        Assert.NotNull(state.AgeRuleCheckedOn);
        Assert.Equal(manual.CategoryNodeId, (await user.RowAsync(history.Last)).CategoryNodeId);
        Assert.Equal(AllocationSource.Manual, (await user.RowAsync(history.Last)).AllocationSource);
        await user.AssertAutomaticAsync(gymRow, history.Gym, AutomaticStage.Ml);
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task Starting_while_one_is_in_progress_returns_the_same_relearn()
    {
        using var user = await EngineUser.CreateAsync(fixture);
        await user.SeedRowAsync("Anything");

        var first = await StartAsync(user);
        var second = await StartAsync(user);

        Assert.Equal(first.RelearnId, second.RelearnId);
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task A_relearn_without_enough_decisions_skips_training_and_completes()
    {
        using var user = await EngineUser.CreateAsync(fixture);
        await user.SeedRowAsync("Only One");

        await StartAsync(user);
        await user.DrainAsync();

        var status = await StatusAsync(user);
        Assert.NotNull(status);
        Assert.Equal("Completed", status.State);
        Assert.True(status.MlSkipped);
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task A_waiting_relearn_can_be_cancelled_and_cancelling_again_changes_nothing()
    {
        using var user = await EngineUser.CreateAsync(fixture);
        await StartAsync(user);

        var cancelled = await RunScoped(user, service => service.CancelAsync(user.UserId, CancellationToken.None));
        Assert.NotNull(cancelled);
        await user.DrainAsync();

        var status = await StatusAsync(user);
        Assert.NotNull(status);
        Assert.Equal("Cancelled", status.State);
        var again = await RunScoped(user, service => service.CancelAsync(user.UserId, CancellationToken.None));
        Assert.Equal("Cancelled", again!.State);
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task A_running_relearn_whose_run_is_gone_is_marked_failed_and_not_resumed()
    {
        using var user = await EngineUser.CreateAsync(fixture);
        var started = await StartAsync(user);
        Guid? dead = Guid.NewGuid();
        DateTimeOffset? expired = DateTimeOffset.UtcNow.AddMinutes(-1);
        await user.QueryAsync(async db =>
        {
            await db.CategorisationRelearns
                .Where(item => item.RelearnId == started.RelearnId)
                .ExecuteUpdateAsync(setters => setters.SetProperty(item => item.State, RelearnState.Running));
            return await db.CategorisationStates
                .Where(state => state.OwnerUserId == user.UserId)
                .ExecuteUpdateAsync(setters => setters
                    .SetProperty(state => state.RunId, dead)
                    .SetProperty(state => state.RunIsRelearn, true)
                    .SetProperty(state => state.RunLeaseExpiresAtUtc, expired));
        });
        var worker = ActivatorUtilities.CreateInstance<CategorisationWorker>(user.Factory.Services);

        await worker.PollOnceAsync(CancellationToken.None);

        var status = await StatusAsync(user);
        Assert.NotNull(status);
        Assert.Equal("Failed", status.State);

        // It is never resumed: later runs leave it ended and unstarted (FR-049).
        await user.DrainAsync();
        var later = await StatusAsync(user);
        Assert.Equal("Failed", later!.State);
        Assert.Null(later.Phase);
        Assert.Equal(started.RelearnId, later.RelearnId);
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task Changes_made_by_a_relearn_say_so_in_the_audit_trail()
    {
        using var user = await EngineUser.CreateAsync(fixture);
        var gym = await user.CategoryAsync("Gym");
        await user.SeedRowAsync("Snap Fitness", gym);
        await user.SeedRowAsync("Snap Fitness");

        await StartAsync(user);
        await user.DrainAsync();

        var audit = Assert.Single(await user.AuditsAsync("TransactionAutoCategorise"));
        Assert.EndsWith(" Confidence 100%. During a full relearn.", audit);
    }

    // FR-045: after one ends, the next press replaces it with a new run.
    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task Starting_again_after_a_relearn_ends_replaces_it()
    {
        using var user = await EngineUser.CreateAsync(fixture);
        await user.SeedRowAsync("Only One");
        var first = await StartAsync(user);
        await user.DrainAsync();
        Assert.Equal("Completed", (await StatusAsync(user))!.State);

        var second = await StartAsync(user);

        Assert.NotEqual(first.RelearnId, second.RelearnId);
        Assert.Equal("Waiting", second.State);
        Assert.Null(second.Phase);
        Assert.Null(second.EndedAtUtc);
        Assert.Equal((0, 0, 0, false), (second.Done, second.Total, second.Skipped, second.MlSkipped));
    }

    // FR-048: with one at a time, the longest waiting relearn goes first, so none is starved.
    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task Waiting_relearns_start_oldest_first()
    {
        using var earlier = await EngineUser.CreateAsync(fixture);
        using var later = await EngineUser.CreateAsync(fixture);
        await earlier.SeedRowAsync("Only One");
        await later.SeedRowAsync("Only One");
        await StartAsync(earlier);
        await StartAsync(later);

        await later.RunAsync(fromSignal: false);
        Assert.Equal("Waiting", (await StatusAsync(later))!.State);

        await earlier.RunAsync(fromSignal: false);
        Assert.Equal("Completed", (await StatusAsync(earlier))!.State);
        await later.RunAsync(fromSignal: false);
        Assert.Equal("Completed", (await StatusAsync(later))!.State);
    }

    // The worker asked for a relearn that is no longer due: what it finds instead is ordinary work.
    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task A_relearn_request_with_no_relearn_due_runs_the_other_work_as_usual()
    {
        using var user = await EngineUser.CreateAsync(fixture);
        var gym = await user.CategoryAsync("Gym");
        var decided = await user.SeedRowAsync("Snap Fitness");
        var matching = await user.SeedRowAsync("Snap Fitness");
        await user.AllocateRowsAsync(gym, decided);

        var result = await user.Runner.RunAsync(user.UserId, "relearn", fromSignal: false, CancellationToken.None);

        Assert.NotNull(result);
        await user.AssertAutomaticAsync(matching, gym, AutomaticStage.Exact);
        Assert.Null(await StatusAsync(user));
    }

    // 075 contracts/metrics.md: a relearn cancelled before it started still ends, and is counted.
    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task Cancelling_a_waiting_relearn_is_counted()
    {
        using var user = await EngineUser.CreateAsync(fixture);
        await StartAsync(user);
        var outcomes = new List<string>();
        using var listener = new MeterListener();
        listener.InstrumentPublished = (instrument, meter) =>
        {
            if (instrument.Name == "clutch.categorisation.relearns")
            {
                meter.EnableMeasurementEvents(instrument);
            }
        };
        listener.SetMeasurementEventCallback<long>((_, _, tags, _) =>
            outcomes.AddRange(tags.ToArray().Select(tag => $"{tag.Value}")));
        listener.Start();

        await RunScoped(user, service => service.CancelAsync(user.UserId, CancellationToken.None));
        await RunScoped(user, service => service.CancelAsync(user.UserId, CancellationToken.None));

        Assert.Equal(["cancelled"], outcomes);
    }
}

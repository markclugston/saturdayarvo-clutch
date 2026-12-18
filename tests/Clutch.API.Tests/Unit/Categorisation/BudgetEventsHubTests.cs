using Clutch.API.Application.Budget;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;

namespace Clutch.API.Tests.Unit.Categorisation;

public sealed class BudgetEventsHubTests : IDisposable
{
    private readonly BudgetEventsHub _hub = new(
        Substitute.For<IServiceScopeFactory>(),
        TimeProvider.System,
        NullLogger<BudgetEventsHub>.Instance)
    {
        MaximumStreams = 2,
    };

    // SEC-001: registering many accounts cannot exhaust an instance's connections.
    [Fact]
    public void The_instance_accepts_at_most_its_total_of_streams_from_all_users()
    {
        using var first = _hub.Subscribe("first");
        var second = _hub.Subscribe("second");

        Assert.NotNull(second);
        Assert.Null(_hub.Subscribe("third"));

        second.Dispose();
        using var third = _hub.Subscribe("third");
        Assert.NotNull(third);
    }

    [Fact]
    public void Ending_a_users_streams_leaves_other_users_streams_open()
    {
        using var mine = _hub.Subscribe("mine")!;
        using var theirs = _hub.Subscribe("theirs")!;

        _hub.EndAll("mine");

        Assert.True(mine.Ended.IsCancellationRequested);
        Assert.False(theirs.Ended.IsCancellationRequested);
    }

    // 075 FR-044: a relearn revision reaches its owner's streams only, and only as it rises.
    [Fact]
    public async Task A_relearn_revision_is_offered_to_its_owner_only_as_it_rises()
    {
        using var mine = _hub.Subscribe("mine")!;
        using var theirs = _hub.Subscribe("theirs")!;

        _hub.PublishRelearn("mine", 3);
        _hub.PublishRelearn("mine", 2);

        using var soon = new CancellationTokenSource(TimeSpan.FromSeconds(1));
        await mine.WaitAsync(soon.Token);
        Assert.Equal((0L, 3L), mine.Latest());
        Assert.Equal((0L, 0L), theirs.Latest());
        using var quiet = new CancellationTokenSource(TimeSpan.FromMilliseconds(100));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => mine.WaitAsync(quiet.Token));
    }

    public void Dispose() => _hub.Dispose();
}

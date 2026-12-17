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

    public void Dispose() => _hub.Dispose();
}

using Clutch.API.Infrastructure.Categorisation;

namespace Clutch.API.Tests.Unit.Categorisation;

public sealed class UserRunGateTests
{
    private readonly UserRunGate _gate = new();

    [Fact]
    public void A_run_and_one_that_may_replace_it_start_at_once()
    {
        Assert.True(_gate.TryEnter(Request("manual")));
        Assert.True(_gate.TryEnter(Request("manual")));
    }

    // Security review F3: a burst of writes starts a bounded number of runs.
    [Fact]
    public void Further_requests_fold_into_one_that_starts_when_a_run_finishes()
    {
        _gate.TryEnter(Request("manual"));
        _gate.TryEnter(Request("manual"));

        Assert.False(_gate.TryEnter(Request("manual")));
        Assert.False(_gate.TryEnter(Request("resume", fromSignal: false)));

        // The kept request takes the finished run's slot, so two are still in flight.
        Assert.Equal(new RunRequest("user", "resume", FromSignal: true), _gate.Exit("user"));
        Assert.False(_gate.TryEnter(Request("manual")));
        Assert.Equal("manual", _gate.Exit("user")!.Trigger);
        Assert.Null(_gate.Exit("user"));
        Assert.True(_gate.TryEnter(Request("manual")));
    }

    [Fact]
    public void Users_never_wait_for_each_other()
    {
        _gate.TryEnter(Request("manual"));
        _gate.TryEnter(Request("manual"));

        Assert.True(_gate.TryEnter(new RunRequest("other", "manual", FromSignal: true)));
    }

    [Fact]
    public void Slots_free_once_every_run_has_finished()
    {
        _gate.TryEnter(Request("manual"));
        _gate.TryEnter(Request("manual"));
        Assert.Null(_gate.Exit("user"));
        Assert.Null(_gate.Exit("user"));

        Assert.True(_gate.TryEnter(Request("manual")));
        Assert.True(_gate.TryEnter(Request("manual")));
    }

    private static RunRequest Request(string trigger, bool fromSignal = true) => new("user", trigger, fromSignal);
}

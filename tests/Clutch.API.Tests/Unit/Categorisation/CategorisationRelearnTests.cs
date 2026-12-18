using Clutch.API.Domain.Categorisation;

namespace Clutch.API.Tests.Unit.Categorisation;

public sealed class CategorisationRelearnTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 18, 0, 0, 0, TimeSpan.Zero);

    [Fact]
    public void A_start_is_waiting_with_no_phase()
    {
        var relearn = CategorisationRelearn.Start("user", Now);

        Assert.Equal(RelearnState.Waiting, relearn.State);
        Assert.Null(relearn.Phase);
        Assert.True(relearn.IsActive);
    }

    [Fact]
    public void Waiting_becomes_running_once()
    {
        var relearn = CategorisationRelearn.Start("user", Now);

        Assert.True(relearn.TryBegin(Now));
        Assert.False(relearn.TryBegin(Now));
        Assert.Equal(RelearnState.Running, relearn.State);
        Assert.Equal(Now, relearn.HeartbeatAtUtc);
    }

    [Fact]
    public void Cancelling_a_waiting_relearn_ends_it_at_once()
    {
        var relearn = CategorisationRelearn.Start("user", Now);

        Assert.True(relearn.TryCancel(Now));

        Assert.Equal(RelearnState.Cancelled, relearn.State);
        Assert.Equal(Now, relearn.EndedAtUtc);
        Assert.False(relearn.TryCancel(Now));
    }

    [Fact]
    public void Cancelling_a_running_relearn_asks_it_to_stop_and_a_second_press_changes_nothing()
    {
        var relearn = Running();

        Assert.True(relearn.TryCancel(Now));
        Assert.Equal(RelearnState.Cancelling, relearn.State);
        Assert.False(relearn.TryCancel(Now));
        Assert.Equal(RelearnState.Cancelling, relearn.State);
    }

    [Fact]
    public void A_phase_resets_progress()
    {
        var relearn = Running();
        relearn.TryBeginPhase(RelearnPhase.Relearning, 6);
        relearn.TryAdvance(4, Now);

        Assert.True(relearn.TryBeginPhase(RelearnPhase.Checking, 0));

        Assert.Equal(0, relearn.Done);
        Assert.Equal(0, relearn.Total);
        Assert.Equal(RelearnPhase.Checking, relearn.Phase);
    }

    [Fact]
    public void Progress_never_goes_backwards()
    {
        var relearn = Running();
        relearn.TryBeginPhase(RelearnPhase.Reallocating, 1000);
        relearn.TryAdvance(500, Now);

        Assert.False(relearn.TryAdvance(100, Now));
        Assert.Equal(500, relearn.Done);
    }

    [Fact]
    public void A_waiting_relearn_has_no_progress_to_change()
    {
        var relearn = CategorisationRelearn.Start("user", Now);

        Assert.False(relearn.TryBeginPhase(RelearnPhase.Relearning, 6));
        Assert.False(relearn.TryAdvance(1, Now));
        Assert.False(relearn.TryAddSkipped(1));
        Assert.False(relearn.TryHeartbeat(Now));
        Assert.False(relearn.TryEnd(RelearnState.Completed, Now));
    }

    [Theory]
    [InlineData(RelearnState.Completed)]
    [InlineData(RelearnState.Failed)]
    public void A_running_relearn_ends_completed_or_failed(RelearnState outcome)
    {
        var relearn = Running();

        Assert.True(relearn.TryEnd(outcome, Now));

        Assert.Equal(outcome, relearn.State);
        Assert.Equal(Now, relearn.EndedAtUtc);
        Assert.False(relearn.IsActive);
    }

    [Fact]
    public void A_running_relearn_cannot_end_cancelled_without_being_asked()
    {
        var relearn = Running();

        Assert.False(relearn.TryEnd(RelearnState.Cancelled, Now));
        Assert.Equal(RelearnState.Running, relearn.State);
    }

    [Theory]
    [InlineData(RelearnState.Completed)]
    [InlineData(RelearnState.Cancelled)]
    [InlineData(RelearnState.Failed)]
    public void A_cancelling_relearn_ends_in_any_outcome_and_only_one_wins(RelearnState outcome)
    {
        var relearn = Running();
        relearn.TryCancel(Now);

        Assert.True(relearn.TryEnd(outcome, Now));
        Assert.False(relearn.TryEnd(RelearnState.Completed, Now));
        Assert.Equal(outcome, relearn.State);
    }

    [Fact]
    public void Skipped_transactions_add_up()
    {
        var relearn = Running();

        relearn.TryAddSkipped(3);
        relearn.TryAddSkipped(2);

        Assert.Equal(5, relearn.Skipped);
    }

    [Fact]
    public void A_new_start_replaces_only_an_ended_relearn()
    {
        var active = Running();
        var oldId = active.RelearnId;
        Assert.False(active.TryRestart(Now));
        Assert.Equal(oldId, active.RelearnId);

        active.TryEnd(RelearnState.Failed, Now);
        Assert.True(active.TryRestart(Now.AddMinutes(1)));

        Assert.NotEqual(oldId, active.RelearnId);
        Assert.Equal(RelearnState.Waiting, active.State);
        Assert.Equal(0, active.Done);
        Assert.Null(active.EndedAtUtc);
    }

    private static CategorisationRelearn Running()
    {
        var relearn = CategorisationRelearn.Start("user", Now);
        relearn.TryBegin(Now);
        return relearn;
    }
}

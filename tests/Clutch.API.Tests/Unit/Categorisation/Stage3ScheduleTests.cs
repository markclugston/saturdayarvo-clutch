using Clutch.API.Domain.Categorisation;

namespace Clutch.API.Tests.Unit.Categorisation;

public sealed class Stage3ScheduleTests
{
    private static readonly DateTimeOffset Start = new(2026, 12, 14, 0, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Nothing_new_needs_no_stage_3() =>
        Assert.Equal(Stage3Status.NotNeeded, At(new("u") { SignalsRevision = 2, MlSignalsRevision = 2 }, 100));

    // User Story 4 scenario 3: actions at 0, 10 and 25 seconds start one run at 55.
    [Fact]
    public void A_run_is_due_thirty_seconds_after_the_latest_change()
    {
        var state = Changed(actions: 3, latest: 25);

        Assert.Equal(Stage3Status.Waiting, At(state, 54));
        Assert.Equal(Stage3Status.Due, At(state, 55));
    }

    // Scenario 6: the fourth categorisation without a pause is overdue at once.
    [Fact]
    public void Four_actions_without_a_pause_are_overdue_only_while_ml_is_active()
    {
        var state = Changed(actions: 4, latest: 15);

        Assert.Equal(Stage3Status.Overdue, At(state, 15));
        Assert.Equal(Stage3Status.Waiting, At(state, 15, mlActive: false));
    }

    // Scenario 7: the overdue run finished at 00:50; a change at 00:40 runs at 01:20.
    [Fact]
    public void The_quiet_period_restarts_when_an_overdue_run_finishes()
    {
        var state = new CategorisationState("u")
        {
            SignalsRevision = 5,
            MlSignalsRevision = 4,
            ManualActionsRevision = 5,
            MlManualActionsRevision = 4,
            LastSignalChangeAtUtc = Start.AddSeconds(40),
            LastOverdueCompletedAtUtc = Start.AddSeconds(50),
        };

        Assert.Equal(Stage3Status.Waiting, At(state, 79));
        Assert.Equal(Stage3Status.Due, At(state, 80));
    }

    [Fact]
    public void Pending_scoring_is_stage_3_work_without_a_signal_change() =>
        Assert.Equal(Stage3Status.Due, At(new("u") { ScoringPending = true }, 0));

    [Fact]
    public void A_failed_stage_3_waits_and_is_skipped_after_the_third_retry()
    {
        var waiting = new CategorisationState("u")
        {
            SignalsRevision = 1,
            Stage3FailedAttempts = 1,
            Stage3RetryNotBeforeUtc = Start.AddSeconds(1),
        };
        var exhausted = new CategorisationState("u") { SignalsRevision = 1, Stage3FailedAttempts = 4 };

        Assert.Equal(Stage3Status.Waiting, At(waiting, 0));
        Assert.Equal(Stage3Status.Due, At(waiting, 2));
        Assert.Equal(Stage3Status.NotNeeded, At(exhausted, 100));
    }

    private static CategorisationState Changed(int actions, int latest) =>
        new("u")
        {
            SignalsRevision = actions,
            ManualActionsRevision = actions,
            LastSignalChangeAtUtc = Start.AddSeconds(latest),
        };

    private static Stage3Status At(CategorisationState state, int seconds, bool mlActive = true) =>
        Stage3Schedule.Evaluate(state, Start.AddSeconds(seconds), mlActive);
}

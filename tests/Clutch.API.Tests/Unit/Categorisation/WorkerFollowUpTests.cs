using Clutch.API.Application.Categorisation;
using Clutch.API.Infrastructure.Categorisation;

namespace Clutch.API.Tests.Unit.Categorisation;

public sealed class WorkerFollowUpTests
{
    // FR-084, FR-087: only a user's own action counts as a manual run.
    [Fact]
    public void Work_left_by_an_overdue_run_is_resumed_not_counted_as_manual() =>
        Assert.Equal(
            [("resume", TimeSpan.Zero)],
            CategorisationWorker.FollowUps(new RunResult("succeeded", WasOverdue: true, RetryAfter: null)));

    [Fact]
    public void A_failed_run_is_retried_after_its_delay() =>
        Assert.Equal(
            [("retry", TimeSpan.FromSeconds(5))],
            CategorisationWorker.FollowUps(new RunResult("failed", WasOverdue: false, TimeSpan.FromSeconds(5))));

    [Fact]
    public void A_finished_run_or_no_run_leaves_nothing() =>
        Assert.Empty(CategorisationWorker.FollowUps(new RunResult("succeeded", WasOverdue: false, RetryAfter: null))
            .Concat(CategorisationWorker.FollowUps(null)));
}

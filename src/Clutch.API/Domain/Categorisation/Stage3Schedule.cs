namespace Clutch.API.Domain.Categorisation;

public enum Stage3Status
{
    NotNeeded,
    Waiting,
    Due,
    Overdue,
}

/// <summary>
/// When stage 3 runs (FR-034, FR-039, FR-055, FR-056), worked out from stored state only, so any
/// instance can pick it up.
/// </summary>
public static class Stage3Schedule
{
    public static Stage3Status Evaluate(CategorisationState state, DateTimeOffset now, bool mlActive)
    {
        var retrainNeeded = state.SignalsRevision != state.MlSignalsRevision;
        if ((!retrainNeeded && !state.ScoringPending)
            || state.Stage3FailedAttempts >= CategorisationSettings.MaximumFailedAttempts)
        {
            return Stage3Status.NotNeeded;
        }

        if (state.Stage3RetryNotBeforeUtc > now)
        {
            return Stage3Status.Waiting;
        }

        var quietFrom = state.LastSignalChangeAtUtc;
        if (quietFrom is null || state.LastOverdueCompletedAtUtc > quietFrom)
        {
            quietFrom = state.LastOverdueCompletedAtUtc;
        }

        if (quietFrom is null || now - quietFrom.Value >= CategorisationSettings.QuietPeriod)
        {
            return Stage3Status.Due;
        }

        return mlActive
            && retrainNeeded
            && state.ManualActionsRevision - state.MlManualActionsRevision >= CategorisationSettings.OverdueManualActions
            ? Stage3Status.Overdue
            : Stage3Status.Waiting;
    }
}

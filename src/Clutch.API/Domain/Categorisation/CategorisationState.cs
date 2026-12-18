namespace Clutch.API.Domain.Categorisation;

/// <summary>
/// One user's engine state: what has changed, what stage 3 has seen, the run lease and the
/// revision the Budget page follows. Stored rows are changed by conditional updates.
/// </summary>
public sealed class CategorisationState
{
    private CategorisationState()
    {
    }

    public CategorisationState(string ownerUserId)
    {
        OwnerUserId = ownerUserId;
    }

    public string OwnerUserId { get; private set; } = string.Empty;

    public long SignalsRevision { get; init; }

    public DateTimeOffset? LastSignalChangeAtUtc { get; init; }

    public long MlSignalsRevision { get; init; }

    public long ManualActionsRevision { get; init; }

    public long MlManualActionsRevision { get; init; }

    public bool ScoringPending { get; init; }

    public int Stage3FailedAttempts { get; init; }

    public DateTimeOffset? Stage3RetryNotBeforeUtc { get; init; }

    public DateTimeOffset? LastOverdueCompletedAtUtc { get; init; }

    public Guid? RunId { get; init; }

    public bool RunIsOverdue { get; init; }

    public bool RunIncludesStage3 { get; init; }

    public long? RunWorkItemId { get; init; }

    public long ViewRevision { get; init; }

    public bool ViewChangesPending { get; init; }

    public DateTimeOffset? RunLeaseExpiresAtUtc { get; init; }

    /// <summary>The last day the age rule check recorded its work for the user; null is release day (FR-007).</summary>
    public DateOnly? AgeRuleCheckedOn { get; init; }

    /// <summary>True while the leased run is a full relearn, which other work never replaces (FR-048).</summary>
    public bool RunIsRelearn { get; init; }

    /// <summary>Raised with every change to the user's relearn row; pushed as the relearn event.</summary>
    public long RelearnRevision { get; init; }
}

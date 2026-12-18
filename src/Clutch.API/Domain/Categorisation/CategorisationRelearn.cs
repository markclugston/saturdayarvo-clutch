namespace Clutch.API.Domain.Categorisation;

public enum RelearnState
{
    Waiting,
    Running,
    Cancelling,
    Completed,
    Cancelled,
    Failed,
}

public enum RelearnPhase
{
    Relearning,
    Checking,
    Reallocating,
}

/// <summary>
/// The user's latest full relearn (at most one row per user). Stored rows are changed by
/// conditional updates on the state read; these methods say which changes are allowed (FR-041, FR-045).
/// </summary>
public sealed class CategorisationRelearn
{
    private CategorisationRelearn()
    {
    }

    public string OwnerUserId { get; private set; } = string.Empty;

    public Guid RelearnId { get; private set; }

    public RelearnState State { get; private set; }

    public RelearnPhase? Phase { get; private set; }

    public bool MlSkipped { get; private set; }

    public int Done { get; private set; }

    public int Total { get; private set; }

    public int Skipped { get; private set; }

    public DateTimeOffset RequestedAtUtc { get; private set; }

    public DateTimeOffset? StartedAtUtc { get; private set; }

    public DateTimeOffset? HeartbeatAtUtc { get; private set; }

    public DateTimeOffset? CancelRequestedAtUtc { get; private set; }

    public DateTimeOffset? EndedAtUtc { get; private set; }

    public DateOnly? ResumeAfterDate { get; private set; }

    public Guid? ResumeAfterId { get; private set; }

    public bool IsActive => State is RelearnState.Waiting or RelearnState.Running or RelearnState.Cancelling;

    public static CategorisationRelearn Start(string ownerUserId, DateTimeOffset now) =>
        new()
        {
            OwnerUserId = ownerUserId,
            RelearnId = Guid.NewGuid(),
            State = RelearnState.Waiting,
            RequestedAtUtc = now,
        };

    /// <summary>A new start replaces the row only when the last relearn has ended.</summary>
    public bool TryRestart(DateTimeOffset now)
    {
        if (IsActive)
        {
            return false;
        }

        RelearnId = Guid.NewGuid();
        State = RelearnState.Waiting;
        Phase = null;
        MlSkipped = false;
        Done = 0;
        Total = 0;
        Skipped = 0;
        RequestedAtUtc = now;
        StartedAtUtc = null;
        HeartbeatAtUtc = null;
        CancelRequestedAtUtc = null;
        EndedAtUtc = null;
        ResumeAfterDate = null;
        ResumeAfterId = null;
        return true;
    }

    /// <summary>Waiting to running: the run took the user's lease.</summary>
    public bool TryBegin(DateTimeOffset now)
    {
        if (State != RelearnState.Waiting)
        {
            return false;
        }

        State = RelearnState.Running;
        StartedAtUtc = now;
        HeartbeatAtUtc = now;
        return true;
    }

    /// <summary>
    /// Waiting ends at once; running is asked to stop at its next safe point. False when there is
    /// nothing to change (already cancelling or ended).
    /// </summary>
    public bool TryCancel(DateTimeOffset now)
    {
        switch (State)
        {
            case RelearnState.Waiting:
                State = RelearnState.Cancelled;
                EndedAtUtc = now;
                return true;
            case RelearnState.Running:
                State = RelearnState.Cancelling;
                CancelRequestedAtUtc = now;
                return true;
            default:
                return false;
        }
    }

    /// <summary>Starts a phase; progress counts from zero again.</summary>
    public bool TryBeginPhase(RelearnPhase phase, int total, bool mlSkipped = false)
    {
        if (State != RelearnState.Running)
        {
            return false;
        }

        Phase = phase;
        Done = 0;
        Total = total;
        MlSkipped = mlSkipped || (MlSkipped && phase != RelearnPhase.Relearning);
        return true;
    }

    public bool TryAdvance(int done, DateTimeOffset now)
    {
        if (State is not (RelearnState.Running or RelearnState.Cancelling) || done < Done)
        {
            return false;
        }

        Done = done;
        HeartbeatAtUtc = now;
        return true;
    }

    public bool TryAddSkipped(int count)
    {
        if (State is not (RelearnState.Running or RelearnState.Cancelling) || count < 0)
        {
            return false;
        }

        Skipped += count;
        return true;
    }

    public bool TryHeartbeat(DateTimeOffset now)
    {
        if (State is not (RelearnState.Running or RelearnState.Cancelling))
        {
            return false;
        }

        HeartbeatAtUtc = now;
        return true;
    }

    /// <summary>Running ends completed or failed; cancelling ends in any of the three.</summary>
    public bool TryEnd(RelearnState outcome, DateTimeOffset now)
    {
        var allowed = State switch
        {
            RelearnState.Running => outcome is RelearnState.Completed or RelearnState.Failed,
            RelearnState.Cancelling => outcome is RelearnState.Completed or RelearnState.Cancelled or RelearnState.Failed,
            _ => false,
        };
        if (!allowed)
        {
            return false;
        }

        State = outcome;
        EndedAtUtc = now;
        return true;
    }
}

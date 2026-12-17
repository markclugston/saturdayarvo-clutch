namespace Clutch.API.Infrastructure.Categorisation;

/// <summary>A request to start a run for a user (see <see cref="CategorisationWorker"/>).</summary>
/// <param name="FromSignal">A write path's own wake-up, which may replace a live run (FR-054).</param>
public sealed record RunRequest(string OwnerUserId, string Trigger, bool FromSignal);

/// <summary>
/// Bounds the runs this instance has in flight for one user: one working and one that may replace
/// it (FR-054). Further requests fold into a single one that starts when a slot frees, so a burst
/// of writes cannot start an unbounded number of runs.
/// </summary>
public sealed class UserRunGate
{
    public const int MaximumInFlight = 2;

    private readonly Lock _gate = new();
    private readonly Dictionary<string, Entry> _users = new(StringComparer.Ordinal);

    /// <summary>True when the run may start now; otherwise it is kept to start later.</summary>
    public bool TryEnter(RunRequest request)
    {
        lock (_gate)
        {
            if (!_users.TryGetValue(request.OwnerUserId, out var entry))
            {
                _users[request.OwnerUserId] = entry = new Entry();
            }

            if (entry.InFlight < MaximumInFlight)
            {
                entry.InFlight++;
                return true;
            }

            // The newest trigger names the run; a write path's wake-up is never lost in the fold.
            entry.Next = request with { FromSignal = request.FromSignal || entry.Next?.FromSignal == true };
            return false;
        }
    }

    /// <summary>Marks a run finished; returns a kept request that may start now, if any.</summary>
    public RunRequest? Exit(string ownerUserId)
    {
        lock (_gate)
        {
            if (!_users.TryGetValue(ownerUserId, out var entry))
            {
                return null;
            }

            if (entry.Next is { } next)
            {
                entry.Next = null;
                return next;
            }

            if (--entry.InFlight == 0)
            {
                _users.Remove(ownerUserId);
            }

            return null;
        }
    }

    private sealed class Entry
    {
        public int InFlight { get; set; }

        public RunRequest? Next { get; set; }
    }
}

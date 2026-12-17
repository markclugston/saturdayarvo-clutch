namespace Clutch.API.Domain.Categorisation;

/// <summary>One manual categorisation that teaches the engine (FR-040).</summary>
public sealed record LearningSignal(
    Guid CategoryId,
    DateTimeOffset DecidedAtUtc,
    DateOnly TransactionDate,
    string DescriptionKey);

/// <summary>
/// What a key's signals agree on: <see cref="CategoryId"/> with <see cref="Agreeing"/> of the
/// <see cref="Considered"/> latest decisions, or null when the key is ambiguous.
/// </summary>
public sealed record ConsensusResult(Guid? CategoryId, int Agreeing, int Considered)
{
    public bool IsAmbiguous => CategoryId is null;
}

public static class Consensus
{
    /// <summary>Null when the key has no signals.</summary>
    public static ConsensusResult? Of(IReadOnlyCollection<LearningSignal> signals)
    {
        if (signals.Count == 0)
        {
            return null;
        }

        var latest = signals
            .OrderByDescending(signal => signal.DecidedAtUtc)
            .ThenByDescending(signal => signal.TransactionDate)
            .Take(CategorisationSettings.ConsensusWindow)
            .ToList();
        var category = latest[0].CategoryId;
        var agreeing = latest.Count(signal => signal.CategoryId == category);
        var required = latest.Count < CategorisationSettings.ConsensusWindow
            ? latest.Count
            : CategorisationSettings.ConsensusAgreement;
        return new ConsensusResult(agreeing >= required ? category : null, agreeing, latest.Count);
    }
}

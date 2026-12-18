namespace Clutch.API.Domain.Categorisation;

/// <summary>One manual categorisation that teaches the engine (074 FR-040).</summary>
public sealed record LearningSignal(
    Guid TransactionId,
    Guid CategoryId,
    DateTimeOffset DecidedAtUtc,
    DateOnly TransactionDate,
    string DescriptionKey,
    decimal Amount);

/// <summary>
/// What a key's signals leave after the 13-month rule: <see cref="CategoryId"/> when exactly one
/// option is left, otherwise null with <see cref="Options"/> the number of categories still named.
/// </summary>
public sealed record CertaintyResult(Guid? CategoryId, int Options, int SetAside, int Signals)
{
    public bool IsCertain => CategoryId is not null;
}

public static class Certainty
{
    /// <summary>Null when the key has no signals (no option, so not certain).</summary>
    /// <param name="signals">In the transaction's direction only (FR-008).</param>
    /// <param name="evaluationDate">The date the 13-month line is counted back from (FR-006).</param>
    public static CertaintyResult? Of(IReadOnlyCollection<LearningSignal> signals, DateOnly evaluationDate)
    {
        if (signals.Count == 0)
        {
            return null;
        }

        var remaining = signals.ToList();
        var setAside = 0;
        if (OptionCount(remaining) > 1)
        {
            var line = evaluationDate.AddMonths(-CategorisationSettings.ConflictAgeMonths);

            // One at a time, oldest first, only while there is still a conflict (FR-006).
            var old = remaining
                .Where(signal => signal.TransactionDate < line)
                .OrderBy(signal => signal.TransactionDate)
                .ThenBy(signal => signal.DecidedAtUtc)
                .ToList();
            foreach (var signal in old)
            {
                if (OptionCount(remaining) <= 1)
                {
                    break;
                }

                remaining.Remove(signal);
                setAside++;
            }
        }

        var options = remaining.Select(signal => signal.CategoryId).Distinct().ToList();
        return new CertaintyResult(options.Count == 1 ? options[0] : null, options.Count, setAside, remaining.Count);
    }

    private static int OptionCount(List<LearningSignal> signals) =>
        signals.Select(signal => signal.CategoryId).Distinct().Count();
}

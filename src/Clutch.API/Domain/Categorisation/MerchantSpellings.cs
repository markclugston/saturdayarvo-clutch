namespace Clutch.API.Domain.Categorisation;

/// <summary>
/// Merchant keys that differ only because the last word was cut short, such as "SHRI DURGA ENTERPR"
/// and "SHRI DURGA ENTERPRIS" (078 FR-001, FR-002, FR-005).
/// </summary>
public sealed class MerchantSpellings
{
    // Each transfer payee is its own merchant (074 FR-020).
    private const string Transfer = "TRANSFER ";

    // The known last words of the names that share every word before them.
    private readonly Dictionary<string, HashSet<string>> _lastWords = new(StringComparer.Ordinal);

    public MerchantSpellings(IEnumerable<string> known)
    {
        foreach (var name in known)
        {
            if (Split(name) is not var (stem, last))
            {
                continue;
            }

            if (!_lastWords.TryGetValue(stem, out var words))
            {
                _lastWords[stem] = words = new HashSet<string>(StringComparer.Ordinal);
            }

            words.Add(last);
        }
    }

    /// <summary>The name first, then the known names that are the same merchant.</summary>
    public IReadOnlyList<string> Of(string name)
    {
        if (Split(name) is not var (stem, last) || !_lastWords.TryGetValue(stem, out var known))
        {
            return [name];
        }

        var words = new HashSet<string>(known, StringComparer.Ordinal) { last };
        return
        [
            name,
            .. known
                .Where(word => word != last
                    && (IsCut(last, word) ? IsOneName(last, words) : IsCut(word, last) && IsOneName(word, words)))
                .Order(StringComparer.Ordinal)
                .Select(word => $"{stem} {word}"),
        ];
    }

    /// <summary>
    /// The name and every known name linked to it by any chain of cuts, ambiguous or not: all
    /// those whose matching a change to this name can affect.
    /// </summary>
    public IReadOnlyList<string> Related(string name)
    {
        if (Split(name) is not var (stem, last) || !_lastWords.TryGetValue(stem, out var known))
        {
            return [name];
        }

        var linked = new HashSet<string>(StringComparer.Ordinal) { last };
        var next = new Queue<string>([last]);
        while (next.TryDequeue(out var word))
        {
            foreach (var other in known.Where(other => IsCut(word, other) || IsCut(other, word)))
            {
                if (linked.Add(other))
                {
                    next.Enqueue(other);
                }
            }
        }

        return [.. linked.Select(word => $"{stem} {word}")];
    }

    private static bool IsCut(string shorter, string longer) =>
        shorter.Length >= CategorisationSettings.MinimumCutWordLength
        && longer.Length > shorter.Length
        && longer.StartsWith(shorter, StringComparison.Ordinal);

    // A cut of two names that are not cuts of each other names neither (FR-005).
    private static bool IsOneName(string shorter, HashSet<string> words)
    {
        var longer = words.Where(word => IsCut(shorter, word)).OrderBy(word => word.Length).ToList();
        return longer.Zip(longer.Skip(1)).All(pair => pair.Second.StartsWith(pair.First, StringComparison.Ordinal));
    }

    // Null for a one-word name, which has no earlier word to agree, and for a transfer payee.
    private static (string Stem, string Last)? Split(string name)
    {
        var space = name.LastIndexOf(' ');
        return space <= 0 || name.StartsWith(Transfer, StringComparison.Ordinal)
            ? null
            : (name[..space], name[(space + 1)..]);
    }
}

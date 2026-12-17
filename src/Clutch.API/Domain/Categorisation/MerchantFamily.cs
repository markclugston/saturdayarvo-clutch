namespace Clutch.API.Domain.Categorisation;

/// <summary>
/// Merchant keys that share a leading name the user's transactions show by itself: "MCDONALDS GATE"
/// belongs with "MCDONALDS" once a transaction reads as just that (FR-024).
/// </summary>
public static class MerchantFamily
{
    // Each transfer payee is its own merchant (FR-020).
    private const string Transfer = "TRANSFER ";

    /// <summary>The key and its shorter leading words, longest first.</summary>
    public static IReadOnlyList<string> Prefixes(string key)
    {
        List<string> prefixes = [key];
        if (key.StartsWith(Transfer, StringComparison.Ordinal))
        {
            return prefixes;
        }

        for (var end = key.LastIndexOf(' '); end > 0; end = key.LastIndexOf(' ', end - 1))
        {
            prefixes.Add(key[..end]);
        }

        return prefixes;
    }

    /// <summary>
    /// The names whose families the key belongs to, nearest first: from the key down to the shortest
    /// leading words that are themselves a known merchant key.
    /// </summary>
    public static IReadOnlyList<string> Names(string key, IReadOnlySet<string> known)
    {
        var prefixes = Prefixes(key);
        var shortest = prefixes.Count - 1;
        while (shortest > 0 && !known.Contains(prefixes[shortest]))
        {
            shortest--;
        }

        return [.. prefixes.Take(shortest + 1)];
    }

    public static bool Includes(string name, string key) =>
        key == name
        || (!key.StartsWith(Transfer, StringComparison.Ordinal)
            && key.StartsWith(name + " ", StringComparison.Ordinal));
}

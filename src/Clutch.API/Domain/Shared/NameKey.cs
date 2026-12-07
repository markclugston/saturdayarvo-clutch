using System.Collections.Frozen;
using System.Text;
using System.Text.Json;

namespace Clutch.API.Domain.Shared;

/// <summary>
/// The rule for names that must be unique: two clash exactly when they differ only by letter case.
/// Services compare by this key, and storage holds it under a unique index.
/// </summary>
public static class NameKey
{
    // The capital of each letter the key raises, pinned so no host's casing data changes a key.
    // Shared with the browser (src/clutch-web/src/lib/nameKeyCapitals.json).
    private static readonly FrozenDictionary<int, int> Capitals = ReadCapitals();

    /// <summary>
    /// Each character raised to its pinned capital, one character for one; any other character,
    /// lone surrogates included, is kept as it is.
    /// </summary>
    public static string For(string name)
    {
        var key = new StringBuilder(name.Length);
        for (var index = 0; index < name.Length; index++)
        {
            var isPair = char.IsSurrogatePair(name, index);
            var code = isPair ? char.ConvertToUtf32(name[index], name[index + 1]) : name[index];
            if (Capitals.TryGetValue(code, out var capital))
            {
                key.Append(char.ConvertFromUtf32(capital));
            }
            else
            {
                key.Append(name, index, isPair ? 2 : 1);
            }

            if (isPair)
            {
                index++;
            }
        }

        return key.ToString();
    }

    private static FrozenDictionary<int, int> ReadCapitals()
    {
        using var stream = typeof(NameKey).Assembly.GetManifestResourceStream(
            "Clutch.API.Domain.Shared.nameKeyCapitals.json")
            ?? throw new InvalidOperationException("The name key capitals are not embedded.");
        var pairs = JsonSerializer.Deserialize<int[][]>(stream)
            ?? throw new InvalidOperationException("The name key capitals are empty.");
        return pairs.ToFrozenDictionary(pair => pair[0], pair => pair[1]);
    }
}

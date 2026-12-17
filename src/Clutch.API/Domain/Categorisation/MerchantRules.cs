using System.Text.Json;

namespace Clutch.API.Domain.Categorisation;

/// <summary>
/// The versioned rule set behind <see cref="MerchantKey"/>. Raising <c>version</c> in
/// MerchantRules.json is the only way to change a rule (FR-023).
/// </summary>
public sealed record MerchantRules(
    int Version,
    IReadOnlyList<string> PaymentPrefixes,
    IReadOnlyList<string> Markers,
    IReadOnlyList<string> WebSuffixes,
    IReadOnlyList<string> RegionCodes,
    IReadOnlyList<string> ChannelWords,
    IReadOnlyList<string> GenericWords)
{
    public static MerchantRules Current { get; } = Read();

    /// <summary>Place names as word arrays, longest first.</summary>
    public static IReadOnlyList<string[]> PlaceNames { get; } = ReadPlaceNames();

    private static MerchantRules Read()
    {
        using var stream = Open("MerchantRules.json");
        return JsonSerializer.Deserialize<MerchantRules>(stream, JsonSerializerOptions.Web)
            ?? throw new InvalidOperationException("The merchant rules are empty.");
    }

    private static string[][] ReadPlaceNames()
    {
        using var reader = new StreamReader(Open("AustralianPlaceNames.txt"));
        var names = new List<string[]>();
        while (reader.ReadLine() is { } line)
        {
            var words = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (words.Length > 0)
            {
                names.Add(words);
            }
        }

        return [.. names.OrderByDescending(words => words.Length)];
    }

    private static Stream Open(string file) =>
        typeof(MerchantRules).Assembly.GetManifestResourceStream($"Clutch.API.Domain.Categorisation.{file}")
        ?? throw new InvalidOperationException($"{file} is not embedded.");
}

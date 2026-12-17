using System.Text.RegularExpressions;

namespace Clutch.API.Domain.Categorisation;

/// <summary>The merchant a description names, by the rules of FR-020; null is no merchant.</summary>
public static partial class MerchantKey
{
    private const string Transfer = "TRANSFER";
    private const int MaximumWords = 3;
    private const int MinimumLength = 3;

    public static string? For(string description)
    {
        var rules = MerchantRules.Current;
        var words = Split(RemoveChannels(DescriptionKey.For(description), rules))
            .Select(word => word.Trim(',', ';', ':', '.', '*', '-', '/', '(', ')'))
            .Where(word => !IsNoise(word))
            .ToList();
        if (words.Count == 0)
        {
            return null;
        }

        if (words[0] == Transfer)
        {
            // Each payee is its own merchant: nothing of the name is removed or cut.
            var payee = words.Skip(1).Where(word => word is not ("TO" or "FROM")).ToList();
            return payee.Count == 0 ? null : Usable(string.Join(' ', [Transfer, .. payee]), rules);
        }

        words = [.. words.Select(word => RemoveWebSuffix(word, rules)).Where(word => word.Length > 0)];
        int before;
        do
        {
            before = words.Count;
            while (words.Count > 1 && rules.RegionCodes.Contains(words[^1]))
            {
                words.RemoveAt(words.Count - 1);
            }

            foreach (var place in MerchantRules.PlaceNames)
            {
                // The first word is never removed as a place name.
                RemoveSequence(words, place, 1);
            }

            foreach (var channel in rules.ChannelWords)
            {
                RemoveSequence(words, channel.Split(' '), 0);
            }
        }
        while (words.Count < before);

        return words.Count == 0 ? null : Usable(string.Join(' ', words.Take(MaximumWords)), rules);
    }

    private static string RemoveChannels(string text, MerchantRules rules)
    {
        foreach (var marker in rules.Markers)
        {
            text = text.Replace(marker, " ", StringComparison.Ordinal);
        }

        text = string.Join(' ', Split(text));
        for (var removed = true; removed;)
        {
            removed = false;
            foreach (var prefix in rules.PaymentPrefixes)
            {
                if (text == prefix || text.StartsWith(prefix + " ", StringComparison.Ordinal))
                {
                    text = text[prefix.Length..].TrimStart();
                    removed = true;
                    break;
                }
            }
        }

        return text;
    }

    private static List<string> Split(string text) =>
        [.. text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)];

    // Dates, times, numbers, masked card numbers, store numbers and reference codes.
    private static bool IsNoise(string word)
    {
        if (word == "&")
        {
            return false;
        }

        if (!word.Any(char.IsLetter) || word[0] == '#' || MaskedRegex().IsMatch(word) || DateOrTimeRegex().IsMatch(word))
        {
            return true;
        }

        // A reference code mixes letters and digits; a name such as 7-ELEVEN keeps them apart.
        return word.Length >= 6
            && word.Any(char.IsDigit)
            && (MixedSegmentRegex().IsMatch(word) || word.Count(char.IsDigit) >= 3);
    }

    private static string RemoveWebSuffix(string word, MerchantRules rules)
    {
        var suffix = rules.WebSuffixes.FirstOrDefault(item => word.EndsWith(item, StringComparison.Ordinal));
        return suffix is null ? word : word[..^suffix.Length];
    }

    private static void RemoveSequence(List<string> words, string[] sequence, int from)
    {
        for (var index = from; index <= words.Count - sequence.Length;)
        {
            if (words.Skip(index).Take(sequence.Length).SequenceEqual(sequence))
            {
                words.RemoveRange(index, sequence.Length);
            }
            else
            {
                index++;
            }
        }
    }

    // A key that is too short, or made only of generic words, is no merchant.
    private static string? Usable(string key, MerchantRules rules)
    {
        if (key.Length < MinimumLength)
        {
            return null;
        }

        var words = Split(key);
        foreach (var generic in rules.GenericWords)
        {
            RemoveSequence(words, generic.Split(' '), 0);
        }

        return words.Count == 0 ? null : key;
    }

    [GeneratedRegex(@"^(X{2,}[-\dX]*|\d*X{3,}[\dX-]*|\*+\d+)$")]
    private static partial Regex MaskedRegex();

    [GeneratedRegex(@"^(\d{1,2}(JAN|FEB|MAR|APR|MAY|JUN|JUL|AUG|SEP|OCT|NOV|DEC)(\d{2}|\d{4})?|\d{1,2}[:.]\d{2}(AM|PM)?)$")]
    private static partial Regex DateOrTimeRegex();

    [GeneratedRegex(@"(\p{L}\d)|(\d\p{L})")]
    private static partial Regex MixedSegmentRegex();
}

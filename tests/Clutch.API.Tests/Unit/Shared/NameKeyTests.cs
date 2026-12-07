using System.Text;
using Clutch.API.Domain.Imports;
using Clutch.API.Domain.Mortgages;
using Clutch.API.Domain.Shared;

namespace Clutch.API.Tests.Unit.Shared;

public sealed class NameKeyTests
{
    // What services and storage compare unique names by; the browser copy runs the same samples
    // (nameKey.test.ts).
    [Fact]
    public void Name_key_agrees_with_the_shared_samples()
    {
        var samples = ParitySamples.Read<NameSample[]>("categoryNameSamples.json");

        Assert.NotEmpty(samples);
        Assert.All(samples, sample => Assert.True(
            sample.Same == string.Equals(
                NameKey.For(sample.Left),
                NameKey.For(sample.Right),
                StringComparison.Ordinal),
            $"Expected {sample.Same} for {sample.Left} and {sample.Right}"));
    }

    // A key is stored in a column no longer than the name's, and a name read back keeps its key.
    [Fact]
    public void Name_key_of_any_character_keeps_its_length_and_is_stable()
    {
        for (var code = 0; code <= 0x10FFFF; code++)
        {
            if (!Rune.IsValid(code))
            {
                continue;
            }

            var name = char.ConvertFromUtf32(code);
            var key = NameKey.For(name);

            Assert.True(name.Length == key.Length, $"U+{code:X4}");
            Assert.True(key == NameKey.For(key), $"U+{code:X4}");
        }
    }

    // The pinned table, shared with the browser, is the whole rule: no host casing is consulted, so
    // every operating system and Unicode version gives the same key.
    [Fact]
    public void Name_key_of_any_character_is_its_pinned_capital_or_itself()
    {
        var capitals = Capitals().ToDictionary(pair => pair[0], pair => pair[1]);

        for (var code = 0; code <= 0x10FFFF; code++)
        {
            if (!Rune.IsValid(code))
            {
                continue;
            }

            var expected = char.ConvertFromUtf32(capitals.GetValueOrDefault(code, code));
            Assert.True(expected == NameKey.For(char.ConvertFromUtf32(code)), $"U+{code:X4}");
        }
    }

    [Fact]
    public void Pinned_capitals_are_one_ascending_same_length_entry_per_letter()
    {
        var capitals = Capitals();
        var letters = capitals.Select(pair => pair[0]).ToHashSet();

        Assert.NotEmpty(capitals);
        Assert.All(capitals, pair => Assert.Equal(2, pair.Length));
        Assert.Equal(capitals.Select(pair => pair[0]).Order(), capitals.Select(pair => pair[0]));
        Assert.Equal(capitals.Length, letters.Count);
        Assert.All(capitals, pair =>
        {
            Assert.True(Rune.IsValid(pair[0]) && Rune.IsValid(pair[1]), $"U+{pair[0]:X4}");
            Assert.NotEqual(pair[0], pair[1]);
            Assert.Equal(new Rune(pair[0]).Utf16SequenceLength, new Rune(pair[1]).Utf16SequenceLength);
            Assert.DoesNotContain(pair[1], letters);
        });
    }

    // Dotless i, long s, and letters whose case pairs arrived in Unicode 16 or later stay as typed.
    [Theory]
    [InlineData(0x131)]
    [InlineData(0x17F)]
    [InlineData(0x19B)]
    [InlineData(0x264)]
    [InlineData(0x1C8A)]
    [InlineData(0xA7CD)]
    [InlineData(0xA7CF)]
    [InlineData(0xA7D3)]
    [InlineData(0xA7D5)]
    [InlineData(0xA7DB)]
    [InlineData(0x10D70)]
    [InlineData(0x10D8F)]
    [InlineData(0x16EBB)]
    [InlineData(0x16ED8)]
    public void A_letter_without_a_pinned_capital_stays_as_typed(int code)
    {
        var letter = char.ConvertFromUtf32(code);

        Assert.Equal(letter, NameKey.For(letter));
    }

    [Fact]
    public void A_mortgage_keys_its_trimmed_name_on_create_and_change()
    {
        var mortgage = Mortgage.Create(
            "user", "  Home ", 1m, 1, new DateOnly(2025, 1, 1), PaymentFrequency.Monthly, [], null,
            DateTimeOffset.UtcNow);
        Assert.Equal("HOME", mortgage.NameKey);

        mortgage.Update(
            " Straße ", 1m, 1, new DateOnly(2025, 1, 1), PaymentFrequency.Monthly, [], null);

        Assert.Equal("STRAßE", mortgage.NameKey);
    }

    [Fact]
    public void A_configuration_keys_its_trimmed_name_on_create_and_change()
    {
        var configuration = CsvFileConfiguration.CreateUserConfiguration(
            "user", "  My Bank ", 1, "{}", DateTimeOffset.UtcNow);
        Assert.Equal("MY BANK", configuration.NameKey);

        configuration.Update(" Straße ", 1, "{}");

        Assert.Equal("STRAßE", configuration.NameKey);
    }

    private static int[][] Capitals() => ParitySamples.Read<int[][]>("nameKeyCapitals.json");

    private sealed record NameSample(string Left, string Right, bool Same);
}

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

    private sealed record NameSample(string Left, string Right, bool Same);
}

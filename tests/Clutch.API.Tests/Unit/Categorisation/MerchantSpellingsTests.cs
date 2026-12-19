using Clutch.API.Domain.Categorisation;

namespace Clutch.API.Tests.Unit.Categorisation;

public sealed class MerchantSpellingsTests
{
    private static IReadOnlyList<string> Of(string name, params string[] known) =>
        new MerchantSpellings(known).Of(name);

    [Theory]
    [InlineData("SHRI DURGA ENTERPR", "SHRI DURGA ENTERPRIS")]
    [InlineData("SHRI DURGA ENTERPRIS", "SHRI DURGA ENTERPR")]
    [InlineData("ACME PRINT", "ACME PRINTERS")]
    public void A_last_word_cut_short_is_the_same_merchant(string name, string other) =>
        Assert.Equal([name, other], Of(name, name, other));

    [Theory]
    [InlineData("ACME CAFE NORTHERN", "ACME BAKERY NORTH")]
    [InlineData("ACME CAR", "ACME CARPETS")]
    [InlineData("WOOLWORTHS", "WOOLWORTHSMETRO")]
    [InlineData("TRANSFER JOHN SMITH", "TRANSFER JOHN SMITHSON")]
    [InlineData("ACME ENTERPR", "ACME ENTERPRIS ONA")]
    public void Other_names_are_not_matched(string name, string other)
    {
        Assert.Equal([name], Of(name, name, other));
        Assert.Equal([other], Of(other, name, other));
    }

    [Theory]
    [InlineData("ACME PRINT")]
    [InlineData("ACME PRINTERS")]
    [InlineData("ACME PRINTING")]
    public void A_cut_of_two_different_names_joins_neither(string name) =>
        Assert.Equal([name], Of(name, "ACME PRINT", "ACME PRINTERS", "ACME PRINTING"));

    [Fact]
    public void Names_that_are_each_a_cut_of_the_next_are_one_merchant() =>
        Assert.Equal(
            ["ACME ENTERP", "ACME ENTERPR", "ACME ENTERPRIS"],
            Of("ACME ENTERP", "ACME ENTERPRIS", "ACME ENTERP", "ACME ENTERPR").Order());

    [Fact]
    public void A_name_not_among_the_known_ones_still_finds_its_spellings() =>
        Assert.Equal(["ACME PRINTE", "ACME PRINTERS"], Of("ACME PRINTE", "ACME PRINTERS"));

    [Fact]
    public void Related_holds_every_linked_name_even_when_ambiguous()
    {
        var spellings = new MerchantSpellings(
            ["ACME PRINT", "ACME PRINTERS", "ACME PRINTING", "ACME CARPETS", "OTHER PRINTERS"]);

        Assert.Equal(
            ["ACME PRINT", "ACME PRINTERS", "ACME PRINTING"],
            spellings.Related("ACME PRINTERS").Order());
    }
}

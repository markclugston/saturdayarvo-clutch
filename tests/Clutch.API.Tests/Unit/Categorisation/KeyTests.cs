using Clutch.API.Domain.Categorisation;
using Clutch.API.Domain.Shared;

namespace Clutch.API.Tests.Unit.Categorisation;

public sealed class DescriptionKeyTests
{
    [Theory]
    [InlineData("Woolworths  Altona", "WOOLWORTHS ALTONA")]
    [InlineData("  snap   fitness  ", "SNAP FITNESS")]
    public void Case_and_extra_spaces_are_ignored(string first, string second) =>
        Assert.Equal(DescriptionKey.For(first), DescriptionKey.For(second));

    [Theory]
    [InlineData("NETFLIX.COM 12/11", "NETFLIX.COM 12/12")]
    [InlineData("SHELL-COLES", "SHELL COLES")]
    public void Every_other_character_counts(string first, string second) =>
        Assert.NotEqual(DescriptionKey.For(first), DescriptionKey.For(second));

    [Fact]
    public void Non_ascii_letters_match_as_names_do() =>
        Assert.Equal(NameKey.For("café"), DescriptionKey.For("CAFé"));
}

public sealed class MerchantKeyTests
{
    // Every row of the FR-020 table.
    [Theory]
    [InlineData("WOOLWORTHS ALTONA", "WOOLWORTHS")]
    [InlineData("WOOLWORTHS NEWPORT 1234", "WOOLWORTHS")]
    [InlineData("WOOLWORTHS ONLINE", "WOOLWORTHS")]
    [InlineData("SNAP FITNESS ALTONA VIC", "SNAP FITNESS")]
    [InlineData("SQ *DUKES COFFEE MELBOURNE", "DUKES COFFEE")]
    [InlineData("NETFLIX.COM 12/11", "NETFLIX")]
    [InlineData("7-ELEVEN 2045 WERRIBEE", "7-ELEVEN")]
    [InlineData("ALTONA BAKERY", "ALTONA BAKERY")]
    [InlineData("BUNNINGS HOPPERS CROSSING", "BUNNINGS")]
    [InlineData("TRANSFER TO JOHN SMITH 0034821", "TRANSFER JOHN SMITH")]
    [InlineData("TRANSFER TO JOHN CITIZEN", "TRANSFER JOHN CITIZEN")]
    [InlineData("TRANSFER 0034821", null)]
    public void The_specified_descriptions_name_their_merchants(string description, string? merchant) =>
        Assert.Equal(merchant, MerchantKey.For(description));

    [Theory]
    [InlineData("WOOLWORTHS ONLINE 1234", "WOOLWORTHS")]
    [InlineData("EFTPOS VISA PURCHASE COLES 4421 AU", "COLES")]
    [InlineData("PAYPAL *SPOTIFY P0A1B2C3D4 XXXX1234", "SPOTIFY")]
    [InlineData("BUNNINGS #221 12NOV 14:05", "BUNNINGS")]
    public void Payment_noise_is_removed(string description, string merchant) =>
        Assert.Equal(merchant, MerchantKey.For(description));

    [Fact]
    public void A_transfer_payee_is_kept_in_full()
    {
        Assert.Equal("TRANSFER JOHN SMITHSON", MerchantKey.For("Transfer to John Smithson"));
        Assert.Equal(
            "TRANSFER ALTONA NEWPORT ONLINE TENNIS CLUB",
            MerchantKey.For("TRANSFER TO ALTONA NEWPORT ONLINE TENNIS CLUB"));
    }

    [Theory]
    [InlineData("TRANSFER")]
    [InlineData("DIRECT DEBIT")]
    [InlineData("PAYMENT")]
    [InlineData("BPAY 1234567")]
    [InlineData("ATM WITHDRAWAL")]
    [InlineData("AB 12")]
    [InlineData("123456")]
    public void Generic_short_and_empty_keys_are_no_merchant(string description) =>
        Assert.Null(MerchantKey.For(description));
}

using Clutch.API.Domain.Shared;

namespace Clutch.API.Tests.Unit.Shared;

public sealed class AmountPrecisionTests
{
    [Theory]
    [InlineData("0")]
    [InlineData("1500")]
    [InlineData("-5000")]
    [InlineData("1.5")]
    [InlineData("1.25")]
    [InlineData("1.2500")]
    public void Up_to_two_decimal_places_is_accepted(string amount) =>
        Assert.True(AmountPrecision.IsValid(Parse(amount)));

    [Theory]
    [InlineData("1.255")]
    [InlineData("-0.001")]
    public void More_than_two_decimal_places_is_refused(string amount) =>
        Assert.False(AmountPrecision.IsValid(Parse(amount)));

    [Fact]
    public void The_refusal_message_states_the_rule() =>
        Assert.Equal("Enter at most 2 decimal places", AmountPrecision.Message);

    [Theory]
    [InlineData("1500", "1500.00")]
    [InlineData("-5", "-5.00")]
    [InlineData("1234.5", "1234.50")]
    public void Amounts_are_written_with_two_decimal_places(string amount, string expected) =>
        Assert.Equal(expected, AmountPrecision.Format(Parse(amount)));

    private static decimal Parse(string value) =>
        decimal.Parse(value, System.Globalization.CultureInfo.InvariantCulture);
}

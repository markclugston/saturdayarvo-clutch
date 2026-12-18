using Clutch.API.Domain.Categorisation;
using Clutch.API.Domain.Transactions;

namespace Clutch.API.Tests.Unit.Categorisation;

public sealed class ConfidenceTests
{
    [Theory]
    [InlineData(0.934, 93)]
    [InlineData(0.996, 99)]
    [InlineData(0.9999, 99)]
    [InlineData(1.0, 99)]
    [InlineData(0.9, 90)]
    public void A_model_confidence_is_rounded_down_and_never_shows_100(double confidence, int expected) =>
        Assert.Equal(expected, Confidence.Percent((decimal)confidence, AutomaticStage.Ml));

    [Theory]
    [InlineData(AutomaticStage.Exact)]
    [InlineData(AutomaticStage.Merchant)]
    public void Steps_one_and_two_show_100(AutomaticStage stage) =>
        Assert.Equal(100, Confidence.Percent(1m, stage));

    [Fact]
    public void A_stored_confidence_has_four_places_and_is_never_rounded_up()
    {
        Assert.Equal(0.9345m, Confidence.Stored(0.93459));
        Assert.Equal(1m, Confidence.Stored(1.2));
        Assert.Equal(0m, Confidence.Stored(-0.1));
    }
}

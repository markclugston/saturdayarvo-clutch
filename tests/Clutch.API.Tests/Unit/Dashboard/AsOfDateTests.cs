using Clutch.API.Api.ProblemDetails;
using Clutch.API.Application.Dashboard;

namespace Clutch.API.Tests.Unit.Dashboard;

public sealed class AsOfDateTests
{
    private const string Title = "The balance sheet request is invalid.";

    // 1 Mar 2026 11:00 UTC: it is 28 Feb at UTC-12 and 2 Mar at UTC+14.
    private static readonly TimeProvider Clock = new FixedClock(new DateTimeOffset(2026, 3, 1, 11, 0, 0, TimeSpan.Zero));

    [Theory]
    [InlineData("2026-02-28")]
    [InlineData("2026-03-01")]
    [InlineData("2026-03-02")]
    public void A_date_that_is_today_somewhere_is_accepted(string value) =>
        Assert.Equal(DateOnly.Parse(value), AsOfDate.Parse(value, Clock, Title));

    private const string WrongKindTitle = "The request has values of the wrong kind.";

    [Theory]
    [InlineData(null, Title, "Enter a date")]
    [InlineData("", Title, "Enter a date")]
    [InlineData("nope", WrongKindTitle, "Enter a valid date")]
    [InlineData("2026-02-30", WrongKindTitle, "Enter a valid date")]
    [InlineData("2026-02-27", Title, "Enter today's date")]
    [InlineData("2026-03-03", Title, "Enter today's date")]
    public void A_missing_malformed_or_out_of_window_date_is_a_400_naming_as_of(string? value, string title, string message)
    {
        var problem = Assert.Throws<ApiProblemException>(() => AsOfDate.Parse(value, Clock, Title));

        Assert.Equal(400, problem.StatusCode);
        Assert.Equal(title, problem.Title);
        Assert.Equal(["asOf"], problem.Errors!.Keys);
        Assert.Equal([message], problem.Errors["asOf"]);
    }

    private sealed class FixedClock(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}

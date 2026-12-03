using Clutch.API.Api.ProblemDetails;
using Clutch.API.Application.Dashboard;

namespace Clutch.API.Tests.Unit.Dashboard;

public sealed class CashAtBankDeltaRequestTests
{
    // 1 Mar 2026 11:00 UTC: it is 28 Feb at UTC-12 and 2 Mar at UTC+14.
    private static readonly TimeProvider Clock = new FixedClock(new DateTimeOffset(2026, 3, 1, 11, 0, 0, TimeSpan.Zero));

    [Theory]
    [InlineData("2026-02-28")]
    [InlineData("2026-03-01")]
    [InlineData("2026-03-02")]
    public void A_date_that_is_today_somewhere_is_accepted(string value) =>
        Assert.Equal(DateOnly.Parse(value), CashAtBankDeltaRequest.ParseAsOf(value, Clock));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("nope")]
    [InlineData("2026-3-1")]
    [InlineData("2026-02-30")]
    [InlineData("01/03/2026")]
    [InlineData("2026-02-27")]
    [InlineData("2026-03-03")]
    public void A_missing_malformed_or_out_of_window_date_is_a_400_naming_as_of(string? value)
    {
        var problem = Assert.Throws<ApiProblemException>(() => CashAtBankDeltaRequest.ParseAsOf(value, Clock));

        Assert.Equal(400, problem.StatusCode);
        Assert.Equal(["asOf"], problem.Errors!.Keys);
    }

    private sealed class FixedClock(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}

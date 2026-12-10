using Clutch.API.Api.Endpoints;
using Clutch.API.Api.ProblemDetails;

namespace Clutch.API.Application.Dashboard;

// The asOf rule shared by the dashboard and balance sheet requests.
public static class AsOfDate
{
    // asOf is the browser's local date, so it must be today somewhere: UTC-12 to UTC+14 (044 research R1).
    public static DateOnly Parse(string? value, TimeProvider timeProvider, string problemTitle)
    {
        var date = QueryValue.Date(value, "asOf") ?? throw Invalid(problemTitle, "Enter a date");
        var now = timeProvider.GetUtcNow().UtcDateTime;
        if (date < DateOnly.FromDateTime(now.AddHours(-12)) || date > DateOnly.FromDateTime(now.AddHours(14)))
        {
            throw Invalid(problemTitle, "Enter today's date");
        }

        return date;
    }

    private static ApiProblemException Invalid(string title, string message) =>
        new(
            StatusCodes.Status400BadRequest,
            title,
            "Correct the named values and try again.",
            new Dictionary<string, string[]> { ["asOf"] = [message] });
}

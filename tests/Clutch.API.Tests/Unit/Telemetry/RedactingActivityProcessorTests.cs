using System.Diagnostics;
using Clutch.API.Infrastructure.Telemetry;

namespace Clutch.API.Tests.Unit.Telemetry;

public sealed class RedactingActivityProcessorTests
{
    [Fact]
    public void Only_allowed_tags_are_kept_and_free_text_is_cleared()
    {
        using var activity = Started();
        activity.SetTag("http.request.method", "GET");
        activity.SetTag("http.route", "/api/assets/{assetId}");
        activity.SetTag("url.path", "/api/assets/secret");
        activity.SetTag("url.query", "?q=secret");
        activity.SetTag("user_agent.original", "secret");
        activity.SetTag("client.address", "secret");
        activity.SetStatus(ActivityStatusCode.Error, "secret");
        activity.TraceStateString = "vendor=secret";

        new RedactingActivityProcessor().OnEnd(activity);

        Assert.Equal(["http.request.method", "http.route"], activity.TagObjects.Select(tag => tag.Key).Order());
        Assert.Equal(ActivityStatusCode.Error, activity.Status);
        Assert.Null(activity.StatusDescription);
        Assert.Null(activity.TraceStateString);
        Assert.True(activity.Recorded);
    }

    [Fact]
    public void The_redacted_exception_event_is_kept()
    {
        using var activity = Started();
        activity.AddEvent(Event("exception", "exception.type", "exception.stacktrace"));

        new RedactingActivityProcessor().OnEnd(activity);

        Assert.Single(activity.Events);
        Assert.True(activity.Recorded);
    }

    [Theory]
    [InlineData("custom", "exception.type")]
    [InlineData("exception", "exception.message")]
    public void A_span_with_any_other_event_is_not_exported(string name, string tag)
    {
        using var activity = Started();
        activity.AddEvent(Event(name, tag));

        new RedactingActivityProcessor().OnEnd(activity);

        Assert.False(activity.Recorded);
    }

    private static Activity Started()
    {
        var activity = new Activity("test") { ActivityTraceFlags = ActivityTraceFlags.Recorded };
        return activity.Start();
    }

    private static ActivityEvent Event(string name, params string[] tags) =>
        new(name, tags: new ActivityTagsCollection(tags.Select(tag => KeyValuePair.Create(tag, (object?)"value"))));
}

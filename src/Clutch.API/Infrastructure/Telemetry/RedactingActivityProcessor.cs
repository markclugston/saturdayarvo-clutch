using System.Diagnostics;
using OpenTelemetry;

namespace Clutch.API.Infrastructure.Telemetry;

/// <summary>
/// Reduces a span to the allowed attributes before export. Register it before any exporter.
/// </summary>
public sealed class RedactingActivityProcessor : BaseProcessor<Activity>
{
    private static readonly HashSet<string> AllowedTags =
    [
        "http.request.method",
        "http.route",
        "http.response.status_code",
        "url.scheme",
        "server.address",
        "server.port",
        "network.protocol.version",
        "error.type",
    ];

    public override void OnEnd(Activity data)
    {
        foreach (var tag in data.TagObjects.Where(tag => !AllowedTags.Contains(tag.Key)).ToList())
        {
            data.SetTag(tag.Key, null);
        }

        // Both are free text: a failure description, and the caller's tracestate header.
        data.SetStatus(data.Status);
        data.TraceStateString = null;

        // An Activity's events cannot be removed, so a span carrying any event other than the
        // redacted exception is not exported at all.
        if (data.Events.Any(item => item.Name != "exception"
            || item.Tags.Any(tag => tag.Key is not ("exception.type" or "exception.stacktrace"))))
        {
            data.ActivityTraceFlags &= ~ActivityTraceFlags.Recorded;
        }
    }
}

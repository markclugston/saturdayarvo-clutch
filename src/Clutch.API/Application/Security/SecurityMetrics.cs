using System.Diagnostics.Metrics;

namespace Clutch.API.Application.Security;

public static class SecurityMetrics
{
    public const string MeterName = "Clutch.API.Security";

    private static readonly Meter Meter = new(MeterName, "1.0.0");
    private static readonly Counter<long> RateLimitRejections =
        Meter.CreateCounter<long>(
            "clutch.security.rate_limit.rejections",
            "{request}",
            "Counts requests refused because too many came in a short time. Endpoint says whether it was sign-in "
            + "or registration. A spike can mean someone is guessing passwords or creating accounts in bulk.");

    // endpoint: sign-in | registration.
    public static void RecordRateLimitRejection(string endpoint) =>
        RateLimitRejections.Add(1, new KeyValuePair<string, object?>("endpoint", endpoint));
}

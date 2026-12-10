using System.Diagnostics;
using System.Diagnostics.Metrics;

namespace Clutch.API.Application.Dashboard;

public static class DashboardMetrics
{
    public const string MeterName = "Clutch.API.Dashboard";

    private static readonly Meter Meter = new(MeterName, "1.0.0");
    private static readonly Counter<long> CashDeltaOutcomes =
        Meter.CreateCounter<long>(
            "clutch.dashboard.cash_delta.outcomes",
            "{read}",
            "Counts each time the dashboard asks for the change in cash at bank over a period, split by outcome. "
            + "Failures mean the dashboard figure is missing.");
    private static readonly Histogram<double> CashDeltaDuration =
        Meter.CreateHistogram<double>(
            "clutch.dashboard.cash_delta.duration",
            "ms",
            "How long working out the change in cash at bank takes, in milliseconds, split by outcome. "
            + "Slow reads make the dashboard slow to load.");

    private static readonly Counter<long> PropertiesOutcomes =
        Meter.CreateCounter<long>(
            "clutch.dashboard.properties.outcomes",
            "{read}",
            "Counts each time the dashboard asks for the property figures, split by outcome. "
            + "Failures mean the Properties tab cannot show the property cards.");
    private static readonly Histogram<double> PropertiesDuration =
        Meter.CreateHistogram<double>(
            "clutch.dashboard.properties.duration",
            "ms",
            "How long working out the property figures takes, in milliseconds, split by outcome. "
            + "Slow reads make the Properties tab slow to load.");

    public static long Start() => Stopwatch.GetTimestamp();

    // outcome: success | invalid | failure.
    public static void RecordPropertiesRead(string outcome, long startedAtTimestamp)
    {
        var tags = new KeyValuePair<string, object?>("outcome", outcome);
        PropertiesOutcomes.Add(1, tags);
        PropertiesDuration.Record(Stopwatch.GetElapsedTime(startedAtTimestamp).TotalMilliseconds, tags);
    }

    // outcome: success | invalid | failure.
    public static void RecordCashDeltaRead(string outcome, long startedAtTimestamp)
    {
        var tags = new KeyValuePair<string, object?>("outcome", outcome);
        CashDeltaOutcomes.Add(1, tags);
        CashDeltaDuration.Record(Stopwatch.GetElapsedTime(startedAtTimestamp).TotalMilliseconds, tags);
    }
}

using System.Diagnostics;
using System.Diagnostics.Metrics;

namespace Clutch.API.Application.Dashboard;

public static class DashboardMetrics
{
    public const string MeterName = "Clutch.API.Dashboard";

    private static readonly Meter Meter = new(MeterName, "1.0.0");
    private static readonly Counter<long> CashDeltaOutcomes =
        Meter.CreateCounter<long>("clutch.dashboard.cash_delta.outcomes", "{read}");
    private static readonly Histogram<double> CashDeltaDuration =
        Meter.CreateHistogram<double>("clutch.dashboard.cash_delta.duration", "ms");

    public static long Start() => Stopwatch.GetTimestamp();

    // outcome: success | invalid | failure.
    public static void RecordCashDeltaRead(string outcome, long startedAtTimestamp)
    {
        var tags = new KeyValuePair<string, object?>("outcome", outcome);
        CashDeltaOutcomes.Add(1, tags);
        CashDeltaDuration.Record(Stopwatch.GetElapsedTime(startedAtTimestamp).TotalMilliseconds, tags);
    }
}

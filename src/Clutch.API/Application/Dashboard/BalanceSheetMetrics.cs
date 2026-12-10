using System.Diagnostics;
using System.Diagnostics.Metrics;

namespace Clutch.API.Application.Dashboard;

public static class BalanceSheetMetrics
{
    public const string MeterName = "Clutch.API.BalanceSheet";

    private static readonly Meter Meter = new(MeterName, "1.0.0");
    private static readonly Counter<long> ReadOutcomes =
        Meter.CreateCounter<long>(
            "clutch.balance_sheet.reads.outcomes",
            "{read}",
            "Counts each time the Balance Sheet page asks for the month-end assets and liabilities, split by outcome. "
            + "Failures mean the page cannot show what the user owns and owes.");
    private static readonly Histogram<double> ReadDuration =
        Meter.CreateHistogram<double>(
            "clutch.balance_sheet.reads.duration",
            "ms",
            "How long working out the Balance Sheet takes, in milliseconds, split by outcome. "
            + "Slow reads make the Balance Sheet page slow to load.");

    public static long Start() => Stopwatch.GetTimestamp();

    // outcome: success | invalid | failure.
    public static void RecordRead(string outcome, long startedAtTimestamp)
    {
        var tags = new KeyValuePair<string, object?>("outcome", outcome);
        ReadOutcomes.Add(1, tags);
        ReadDuration.Record(Stopwatch.GetElapsedTime(startedAtTimestamp).TotalMilliseconds, tags);
    }
}

using System.Diagnostics;
using System.Diagnostics.Metrics;

namespace Clutch.API.Application.Accounts;

// Tags carry the outcome only: never ids, descriptions or amounts.
public static class AccountMetrics
{
    public const string MeterName = "Clutch.API.Accounts";

    private static readonly Meter Meter = new(MeterName, "1.0.0");
    private static readonly Counter<long> DeleteOutcomes =
        Meter.CreateCounter<long>("clutch.account.delete.outcomes", "{delete}");
    private static readonly Histogram<double> DeleteDuration =
        Meter.CreateHistogram<double>("clutch.account.delete.duration", "ms");

    public static long Start() => Stopwatch.GetTimestamp();

    // outcome: success | not_found | import_processing | failure.
    public static void RecordDelete(string outcome, long startedAtTimestamp)
    {
        var tag = new KeyValuePair<string, object?>("outcome", outcome);
        DeleteOutcomes.Add(1, tag);
        DeleteDuration.Record(Stopwatch.GetElapsedTime(startedAtTimestamp).TotalMilliseconds, tag);
    }
}

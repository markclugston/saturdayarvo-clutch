using System.Diagnostics;
using System.Diagnostics.Metrics;

namespace Clutch.API.Application.AvailableBalances;

// Tags carry the outcome only: never ids, dates or amounts.
public static class AvailableBalanceMetrics
{
    public const string MeterName = "Clutch.API.AvailableBalances";

    private static readonly Meter Meter = new(MeterName, "1.0.0");
    private static readonly Instruments Create = Instrument("clutch.available_balance.create", "{create}");
    private static readonly Instruments Delete = Instrument("clutch.available_balance.delete", "{delete}");

    public static long Start() => Stopwatch.GetTimestamp();

    public static void RecordCreate(string outcome, long startedAtTimestamp) =>
        Record(Create, outcome, startedAtTimestamp);

    public static void RecordDelete(string outcome, long startedAtTimestamp) =>
        Record(Delete, outcome, startedAtTimestamp);

    private static Instruments Instrument(string name, string unit) =>
        new(
            Meter.CreateCounter<long>($"{name}.outcomes", unit),
            Meter.CreateHistogram<double>($"{name}.duration", "ms"));

    private static void Record(Instruments instruments, string outcome, long startedAtTimestamp)
    {
        var tag = new KeyValuePair<string, object?>("outcome", outcome);
        instruments.Outcomes.Add(1, tag);
        instruments.Duration.Record(Stopwatch.GetElapsedTime(startedAtTimestamp).TotalMilliseconds, tag);
    }

    private sealed record Instruments(Counter<long> Outcomes, Histogram<double> Duration);
}

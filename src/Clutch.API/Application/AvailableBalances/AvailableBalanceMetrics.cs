using System.Diagnostics;
using System.Diagnostics.Metrics;

namespace Clutch.API.Application.AvailableBalances;

// Tags carry the outcome only: never ids, dates or amounts.
public static class AvailableBalanceMetrics
{
    public const string MeterName = "Clutch.API.AvailableBalances";

    private static readonly Meter Meter = new(MeterName, "1.0.0");
    private static readonly Instruments Create = Instrument(
        "clutch.available_balance.create",
        "{create}",
        "Counts each attempt to record an account's available balance, split by outcome. "
        + "Failures mean balance figures are not being kept.",
        "How long recording an available balance takes, in milliseconds, split by outcome. "
        + "Slow saves keep people waiting.");
    private static readonly Instruments Delete = Instrument(
        "clutch.available_balance.delete",
        "{delete}",
        "Counts each attempt to delete a recorded available balance, split by outcome. "
        + "Failures mean people cannot correct their balance figures.",
        "How long deleting an available balance takes, in milliseconds, split by outcome. "
        + "Slow deletes keep people waiting.");

    public static long Start() => Stopwatch.GetTimestamp();

    public static void RecordCreate(string outcome, long startedAtTimestamp) =>
        Record(Create, outcome, startedAtTimestamp);

    public static void RecordDelete(string outcome, long startedAtTimestamp) =>
        Record(Delete, outcome, startedAtTimestamp);

    private static Instruments Instrument(
        string name,
        string unit,
        string outcomesDescription,
        string durationDescription) =>
        new(
            Meter.CreateCounter<long>($"{name}.outcomes", unit, outcomesDescription),
            Meter.CreateHistogram<double>($"{name}.duration", "ms", durationDescription));

    private static void Record(Instruments instruments, string outcome, long startedAtTimestamp)
    {
        var tag = new KeyValuePair<string, object?>("outcome", outcome);
        instruments.Outcomes.Add(1, tag);
        instruments.Duration.Record(Stopwatch.GetElapsedTime(startedAtTimestamp).TotalMilliseconds, tag);
    }

    private sealed record Instruments(Counter<long> Outcomes, Histogram<double> Duration);
}

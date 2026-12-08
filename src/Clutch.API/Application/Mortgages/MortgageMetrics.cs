using System.Diagnostics;
using System.Diagnostics.Metrics;

namespace Clutch.API.Application.Mortgages;

public static class MortgageMetrics
{
    public const string MeterName = "Clutch.API.Mortgages";

    private static readonly Meter Meter = new(MeterName, "1.0.0");
    private static readonly Counter<long> SaveOutcomes =
        Meter.CreateCounter<long>(
            "clutch.mortgage.save.outcomes",
            "{save}",
            "Counts each attempt to save a mortgage. Operation says create or update; outcome says whether it "
            + "succeeded or why not, such as someone else changing it first. Failures mean changes are not kept.");
    private static readonly Histogram<double> SaveDuration =
        Meter.CreateHistogram<double>(
            "clutch.mortgage.save.duration",
            "ms",
            "How long saving a mortgage takes, in milliseconds, split by create or update and by outcome. "
            + "Slow saves keep people waiting.");
    private static readonly Counter<long> DeleteOutcomes =
        Meter.CreateCounter<long>(
            "clutch.mortgage.delete.outcomes",
            "{delete}",
            "Counts each attempt to delete a mortgage, split by outcome. "
            + "Failures mean people cannot remove mortgages.");
    private static readonly Histogram<double> DeleteDuration =
        Meter.CreateHistogram<double>(
            "clutch.mortgage.delete.duration",
            "ms",
            "How long deleting a mortgage takes, in milliseconds, split by outcome. "
            + "Slow deletes keep people waiting.");

    private static readonly Counter<long> BalanceOutcomes =
        Meter.CreateCounter<long>(
            "clutch.mortgage.balances.outcomes",
            "{read}",
            "Counts each request for a loan's balance over time. Mode says whether the balances came from the "
            + "loan's mortgage schedule (mortgage) or, with no schedule, from its transactions alone (fallback); "
            + "outcome says whether it succeeded or why not. Failures mean loan charts are missing.");
    private static readonly Histogram<double> BalanceDuration =
        Meter.CreateHistogram<double>(
            "clutch.mortgage.balances.duration",
            "ms",
            "How long working out a loan's balances takes, in milliseconds, split by mode (mortgage schedule or "
            + "transactions alone) and by outcome. Slow reads delay the loan charts.");

    public static long Start() => Stopwatch.GetTimestamp();

    // operation: create | update. outcome: success | invalid | conflict | not_found | failure.
    public static void RecordSave(string operation, string outcome, long startedAtTimestamp)
    {
        var tags = new KeyValuePair<string, object?>[]
        {
            new("operation", operation),
            new("outcome", outcome),
        };
        SaveOutcomes.Add(1, tags);
        SaveDuration.Record(Stopwatch.GetElapsedTime(startedAtTimestamp).TotalMilliseconds, tags);
    }

    // mode: mortgage | fallback. outcome: success | invalid | not_found | failure.
    public static void RecordBalanceRead(string mode, string outcome, long startedAtTimestamp)
    {
        var tags = new KeyValuePair<string, object?>[]
        {
            new("mode", mode),
            new("outcome", outcome),
        };
        BalanceOutcomes.Add(1, tags);
        BalanceDuration.Record(Stopwatch.GetElapsedTime(startedAtTimestamp).TotalMilliseconds, tags);
    }

    public static void RecordDelete(string outcome, long startedAtTimestamp)
    {
        var tags = new KeyValuePair<string, object?>("outcome", outcome);
        DeleteOutcomes.Add(1, tags);
        DeleteDuration.Record(Stopwatch.GetElapsedTime(startedAtTimestamp).TotalMilliseconds, tags);
    }
}

using System.Diagnostics;
using System.Diagnostics.Metrics;

namespace Clutch.API.Application.Budget;

public static class BudgetReviewMetrics
{
    public const string MeterName = "Clutch.API.BudgetReview";

    private static readonly Meter Meter = new(MeterName, "1.0.0");
    private static readonly Counter<long> Outcomes =
        Meter.CreateCounter<long>(
            "clutch.budget_review.changes.outcomes",
            "{change}",
            "Counts each transaction allocation and category budget change on the Budget page, split by operation "
            + "(allocate, set_budget, clear_budget) and outcome. Failures mean a spending review change was not saved.");
    private static readonly Histogram<double> Duration =
        Meter.CreateHistogram<double>(
            "clutch.budget_review.changes.duration",
            "ms",
            "How long saving a Budget page change takes, in milliseconds, split by operation and outcome. "
            + "Slow saves make allocating transactions feel unresponsive.");

    private static readonly Counter<long> Notes =
        Meter.CreateCounter<long>(
            "clutch.budget_review.notes.outcomes",
            "{save}",
            "Counts each transaction note save on the Budget page, split by outcome: added, edited, removed, or "
            + "conflict (refused because the note had changed elsewhere). Many conflicts mean people have to redo edits.");

    // outcome: added | edited | removed | conflict.
    public static void RecordNote(string outcome) => Notes.Add(1, new KeyValuePair<string, object?>("outcome", outcome));

    public static long Start() => Stopwatch.GetTimestamp();

    // operation: allocate | set_budget | clear_budget. outcome: success | invalid | not_found | error.
    public static void Record(string operation, string outcome, long startedAtTimestamp)
    {
        var tags = new TagList
        {
            { "operation", operation },
            { "outcome", outcome },
        };
        Outcomes.Add(1, tags);
        Duration.Record(Stopwatch.GetElapsedTime(startedAtTimestamp).TotalMilliseconds, tags);
    }
}

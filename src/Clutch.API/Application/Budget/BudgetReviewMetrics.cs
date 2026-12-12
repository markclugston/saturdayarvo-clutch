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

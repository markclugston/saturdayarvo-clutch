using System.Diagnostics;
using System.Diagnostics.Metrics;

namespace Clutch.API.Application.Assets;

// Tags carry the operation and outcome only: never ids, names or values.
public static class AssetMetrics
{
    public const string MeterName = "Clutch.API.Assets";

    private static readonly Meter Meter = new(MeterName, "1.0.0");
    private static readonly Instruments Save = Create(
        "clutch.asset.save",
        "{save}",
        "Counts each attempt to save an asset. Operation says whether it was a new asset (create) or a change "
        + "(update); outcome says whether it succeeded or why not. Failures mean people's asset changes are being lost.",
        "How long saving an asset takes, in milliseconds, split by create or update and by outcome. "
        + "Shows whether saving feels slow.");
    private static readonly Instruments Delete = Create(
        "clutch.asset.delete",
        "{delete}",
        "Counts each attempt to delete an asset, split by outcome. Failures mean people cannot remove assets.",
        "How long deleting an asset takes, in milliseconds, split by outcome. "
        + "Slow deletes keep people waiting.");
    private static readonly Instruments Acquire = Create(
        "clutch.asset.edit.acquire",
        "{operation}",
        "Counts each request to start editing an asset, which reserves it so two people cannot change it at once. "
        + "Split by outcome, including when someone else already holds it. "
        + "Many refusals mean people are blocked from editing.",
        "How long a request to start editing an asset takes, in milliseconds, split by outcome. "
        + "Slow requests delay the start of editing.");
    private static readonly Instruments End = Create(
        "clutch.asset.edit.end",
        "{operation}",
        "Counts each request to finish editing an asset and release the reservation, split by outcome. "
        + "Failures can leave an asset locked until its reservation expires.",
        "How long finishing an asset edit takes, in milliseconds, split by outcome. "
        + "Slow requests keep people waiting to leave the edit.");
    private static readonly Instruments Status = Create(
        "clutch.asset.edit.status",
        "{operation}",
        "Counts each check of whether an asset is free to edit or reserved by someone, split by outcome. "
        + "Shows how often the page checks and whether those checks fail.",
        "How long checking an asset's edit reservation takes, in milliseconds, split by outcome. "
        + "These checks repeat often, so slow ones add up.");
    private static readonly Counter<long> Expired =
        Meter.CreateCounter<long>(
            "clutch.asset.edit.expired",
            "{edit}",
            "Counts asset edit reservations found to have timed out without being finished. Operation says whether "
            + "this was found when someone tried to start editing (acquire) or to finish (release). "
            + "A rise means people are leaving edits open or losing their connection.");

    public static long Start() => Stopwatch.GetTimestamp();

    // operation: create | update.
    public static void RecordSave(string operation, string outcome, long startedAtTimestamp) =>
        Record(Save, operation, outcome, startedAtTimestamp);

    public static void RecordDelete(string outcome, long startedAtTimestamp) =>
        Record(Delete, "delete", outcome, startedAtTimestamp);

    public static void RecordAcquire(string outcome, long startedAtTimestamp) =>
        Record(Acquire, "acquire", outcome, startedAtTimestamp);

    public static void RecordEnd(string outcome, long startedAtTimestamp) =>
        Record(End, "end", outcome, startedAtTimestamp);

    public static void RecordStatus(string outcome, long startedAtTimestamp) =>
        Record(Status, "status", outcome, startedAtTimestamp);

    // operation: acquire | release, whichever persisted the expiry.
    public static void RecordExpired(string operation) =>
        Expired.Add(
            1,
            new KeyValuePair<string, object?>("operation", operation),
            new KeyValuePair<string, object?>("outcome", "expired"));

    private static Instruments Create(
        string name,
        string unit,
        string outcomesDescription,
        string durationDescription) =>
        new(
            Meter.CreateCounter<long>($"{name}.outcomes", unit, outcomesDescription),
            Meter.CreateHistogram<double>($"{name}.duration", "ms", durationDescription));

    private static void Record(Instruments instruments, string operation, string outcome, long startedAtTimestamp)
    {
        var tags = new KeyValuePair<string, object?>[]
        {
            new("operation", operation),
            new("outcome", outcome),
        };
        instruments.Outcomes.Add(1, tags);
        instruments.Duration.Record(Stopwatch.GetElapsedTime(startedAtTimestamp).TotalMilliseconds, tags);
    }

    private sealed record Instruments(Counter<long> Outcomes, Histogram<double> Duration);
}

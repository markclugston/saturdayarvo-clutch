using System.Diagnostics;
using System.Diagnostics.Metrics;
using Clutch.API.Domain.Transactions;

namespace Clutch.API.Application.Categorisation;

/// <summary>contracts/metrics.md. No tag carries a user, transaction or other unbounded value.</summary>
public static class CategorisationMetrics
{
    public const string MeterName = "Clutch.API.Categorisation";

    private static readonly Meter Meter = new(MeterName, "1.1.0");
    private static long pendingUsers;

    private static readonly Counter<long> Started = Meter.CreateCounter<long>(
        "clutch.categorisation.runs.started",
        "{run}",
        "Counts each automatic categorisation run as it starts, split by what started it (trigger: a user change, "
        + "a retry, a full relearn the user asked for, or the daily check that re-decides keys whose old decisions "
        + "have aged out). It shows how hard the engine is working; a sudden rise points to repeated retries or a "
        + "burst of user changes.");

    private static readonly Counter<long> Failed = Meter.CreateCounter<long>(
        "clutch.categorisation.runs.failed",
        "{run}",
        "Counts categorisation runs that ended with an error, split by what started them (trigger). Failures "
        + "delay automatic categorisation and are retried.");

    private static readonly Histogram<double> RunDuration = Meter.CreateHistogram<double>(
        "clutch.categorisation.runs.duration",
        "s",
        "How long each categorisation run took, in seconds, split by trigger, the furthest matching stage that "
        + "looked at a transaction (furthest_stage) and how it ended (outcome: succeeded, failed, or stopped by a "
        + "newer run). Long runs delay automatic categorisation.");

    private static readonly Counter<long> Changes = Meter.CreateCounter<long>(
        "clutch.categorisation.changes",
        "{transaction}",
        "Counts transactions the engine categorised, moved or returned to Unallocated, or whose stored confidence "
        + "alone changed (change), split by the matching stage (stage). It shows how much work the engine saves "
        + "users.");

    private static readonly Counter<long> Corrections = Meter.CreateCounter<long>(
        "clutch.categorisation.corrections",
        "{transaction}",
        "Counts automatic categorisations a user changed, split by the matching stage that made them (stage). "
        + "A rising count means the engine is getting categories wrong.");

    private static readonly Counter<long> Abstentions = Meter.CreateCounter<long>(
        "clutch.categorisation.abstentions",
        "{transaction}",
        "Counts transactions left Unallocated although there was some evidence, split by why (reason: the model "
        + "was not confident enough, or the description or merchant had more than one option and the model did "
        + "not settle it). The engine prefers no category to a wrong one; this shows how often that happens.");

    private static readonly Counter<long> Relearns = Meter.CreateCounter<long>(
        "clutch.categorisation.relearns",
        "{relearn}",
        "Counts full relearns a user asked for, as each ends, split by how it ended (outcome: completed, "
        + "cancelled or failed). A rise in failures means users cannot retrain and reallocate their transactions.");

    private static readonly Histogram<double> Training = Meter.CreateHistogram<double>(
        "clutch.categorisation.training.duration",
        "s",
        "How long each machine-learning model training and accuracy check took, in seconds, split by outcome "
        + "(usable, unusable, failed). Slow or failing training delays categorisation of new merchants.");

    private static readonly Counter<long> BatchesFailed = Meter.CreateCounter<long>(
        "clutch.categorisation.batches.failed",
        "{batch}",
        "Counts failed attempts to apply a group of categorisations, split by whether it will be retried or was "
        + "skipped (outcome). Skipped groups leave transactions uncategorised.");

    private static readonly UpDownCounter<long> EventStreams = Meter.CreateUpDownCounter<long>(
        "clutch.categorisation.event_streams",
        "{stream}",
        "Open Budget page update streams on this instance. It shows how many pages are waiting to refresh.");

    private static readonly Histogram<double> RevisionPoll = Meter.CreateHistogram<double>(
        "clutch.categorisation.revision_poll.duration",
        "s",
        "How long each once-a-second check for changes on behalf of open Budget pages took, in seconds. Slow "
        + "checks delay page refreshes and load the database.");

    static CategorisationMetrics()
    {
        Meter.CreateObservableGauge(
            "clutch.categorisation.pending_users",
            () => Interlocked.Read(ref pendingUsers),
            "{user}",
            "Users with categorisation work still waiting when this instance last looked. A count that stays high "
            + "means the engine is falling behind.");
    }

    public static void RunStarted(string trigger) => Started.Add(1, new KeyValuePair<string, object?>("trigger", trigger));

    public static void RunFailed(string trigger) => Failed.Add(1, new KeyValuePair<string, object?>("trigger", trigger));

    public static void RunFinished(string trigger, string furthestStage, string outcome, TimeSpan duration)
    {
        var tags = new TagList
        {
            { "trigger", trigger },
            { "furthest_stage", furthestStage },
            { "outcome", outcome },
        };
        RunDuration.Record(duration.TotalSeconds, tags);
    }

    public static void Change(AutomaticStage stage, string change)
    {
        var tags = new TagList
        {
            { "stage", StageTag(stage) },
            { "change", change },
        };
        Changes.Add(1, tags);
    }

    public static void Correction(AutomaticStage stage) =>
        Corrections.Add(1, new KeyValuePair<string, object?>("stage", StageTag(stage)));

    public static void Abstention(string reason) =>
        Abstentions.Add(1, new KeyValuePair<string, object?>("reason", reason));

    public static void RelearnEnded(string outcome) =>
        Relearns.Add(1, new KeyValuePair<string, object?>("outcome", outcome));

    public static void TrainingFinished(string outcome, TimeSpan duration) =>
        Training.Record(duration.TotalSeconds, new KeyValuePair<string, object?>("outcome", outcome));

    public static void BatchFailed(string outcome) =>
        BatchesFailed.Add(1, new KeyValuePair<string, object?>("outcome", outcome));

    public static void StreamOpened(int delta) => EventStreams.Add(delta);

    public static void RevisionRead(TimeSpan duration) => RevisionPoll.Record(duration.TotalSeconds);

    public static void SetPendingUsers(long count) => Interlocked.Exchange(ref pendingUsers, count);

    private static string StageTag(AutomaticStage stage) =>
        stage switch
        {
            AutomaticStage.Exact => "exact",
            AutomaticStage.Merchant => "merchant",
            _ => "ml",
        };
}

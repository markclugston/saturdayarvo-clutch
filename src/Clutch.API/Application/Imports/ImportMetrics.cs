using System.Diagnostics;
using System.Diagnostics.Metrics;

namespace Clutch.API.Application.Imports;

public static class ImportMetrics
{
    public const string MeterName = "Clutch.API.Imports";

    private static readonly Meter Meter = new(MeterName, "1.0.0");
    private static readonly Counter<long> ImportOutcomes =
        Meter.CreateCounter<long>(
            "clutch.import.outcomes",
            "{import}",
            "Counts each confirmed bank file import, split into success or failure. "
            + "The main signal that people can bring their transactions in.");
    private static readonly Counter<long> ImportFailures =
        Meter.CreateCounter<long>(
            "clutch.import.failures",
            "{import}",
            "Counts import work that failed, split by the step that failed: confirming an import, or creating, "
            + "updating or deleting a saved file layout. Use it to alert on any import problem.");
    private static readonly Counter<long> ImportedTransactions =
        Meter.CreateCounter<long>(
            "clutch.import.transactions",
            "{transaction}",
            "Counts transactions added by successful imports. Shows how much data people are bringing in.");
    private static readonly Histogram<double> ImportDuration =
        Meter.CreateHistogram<double>(
            "clutch.import.duration",
            "ms",
            "How long confirming an import takes, in milliseconds, split by outcome. "
            + "Long imports keep people waiting.");
    private static readonly Histogram<double> ImportRate =
        Meter.CreateHistogram<double>(
            "clutch.import.transactions_per_minute",
            "transaction/min",
            "How many transactions a successful import adds per minute. "
            + "A drop means imports are getting slower for the same amount of data.");
    private static readonly Counter<long> ConfigurationCreateOutcomes =
        Meter.CreateCounter<long>(
            "clutch.import.configuration_create.outcomes",
            "{configuration}",
            "Counts each attempt to save a new bank file layout (which columns hold the date, amount and so on), "
            + "split by outcome, such as the name already being taken. Failures mean layouts cannot be reused.");
    private static readonly Histogram<double> ConfigurationCreateDuration =
        Meter.CreateHistogram<double>(
            "clutch.import.configuration_create.duration",
            "ms",
            "How long saving a new bank file layout takes, in milliseconds, split by outcome. "
            + "Slow saves hold up an import.");
    private static readonly Counter<long> ConfigurationUpdateOutcomes =
        Meter.CreateCounter<long>(
            "clutch.import.configuration_update.outcomes",
            "{configuration}",
            "Counts each attempt to change a saved bank file layout, split by outcome. "
            + "Failures mean people cannot fix a layout that reads their file wrongly.");
    private static readonly Histogram<double> ConfigurationUpdateDuration =
        Meter.CreateHistogram<double>(
            "clutch.import.configuration_update.duration",
            "ms",
            "How long changing a saved bank file layout takes, in milliseconds, split by outcome. "
            + "Slow changes keep people waiting.");
    private static readonly Counter<long> ConfigurationDeleteOutcomes =
        Meter.CreateCounter<long>(
            "clutch.import.configuration_delete.outcomes",
            "{configuration}",
            "Counts each attempt to delete a saved bank file layout, split by outcome. "
            + "Failures mean people cannot remove layouts they no longer use.");
    private static readonly Histogram<double> ConfigurationDeleteDuration =
        Meter.CreateHistogram<double>(
            "clutch.import.configuration_delete.duration",
            "ms",
            "How long deleting a saved bank file layout takes, in milliseconds, split by outcome. "
            + "Slow deletes keep people waiting.");
    private static readonly Counter<long> CoordinationOutcomes =
        Meter.CreateCounter<long>(
            "clutch.import.coordination.outcomes",
            "{operation}",
            "Counts the checks that stop two imports into the same account at once. Operation is checking whether "
            + "an import is in progress (status), taking the account for an import (claim) or finishing it (end); "
            + "outcome says whether it succeeded, found the account free (available) or busy (blocked), "
            + "or why it failed, such as the import having expired.");
    private static readonly Counter<long> CoordinationFailures =
        Meter.CreateCounter<long>(
            "clutch.import.coordination.failures",
            "{operation}",
            "Counts import coordination checks with any outcome other than success, split by operation and outcome. "
            + "This includes the normal answer that an account is free (available), so choose outcomes "
            + "before alerting on blocked or lost imports.");
    private static readonly Histogram<double> CoordinationDuration =
        Meter.CreateHistogram<double>(
            "clutch.import.coordination.duration",
            "ms",
            "How long each import coordination check takes, in milliseconds, split by operation and outcome. "
            + "Slow checks delay imports.");

    public static ImportMeasurement StartImport() => new();

    public static long StartConfigurationOperation() => Stopwatch.GetTimestamp();

    public static CoordinationMeasurement StartCoordination(ImportCoordinationOperation operation) =>
        new(operation);

    public static void RecordConfigurationCreate(string outcome, long startedAtTimestamp) =>
        RecordConfiguration(
            "configuration_create",
            ConfigurationCreateOutcomes,
            ConfigurationCreateDuration,
            outcome,
            startedAtTimestamp);

    public static void RecordConfigurationUpdate(string outcome, long startedAtTimestamp) =>
        RecordConfiguration(
            "configuration_update",
            ConfigurationUpdateOutcomes,
            ConfigurationUpdateDuration,
            outcome,
            startedAtTimestamp);

    public static void RecordConfigurationDelete(string outcome, long startedAtTimestamp) =>
        RecordConfiguration(
            "configuration_delete",
            ConfigurationDeleteOutcomes,
            ConfigurationDeleteDuration,
            outcome,
            startedAtTimestamp);

    private static void RecordConfiguration(
        string operation,
        Counter<long> outcomes,
        Histogram<double> duration,
        string outcome,
        long startedAtTimestamp)
    {
        var tags = new KeyValuePair<string, object?>("outcome", outcome);
        outcomes.Add(1, tags);
        duration.Record(Stopwatch.GetElapsedTime(startedAtTimestamp).TotalMilliseconds, tags);
        if (outcome == "failed")
        {
            ImportFailures.Add(1, new KeyValuePair<string, object?>("operation", operation));
        }
    }

    public sealed class ImportMeasurement : IDisposable
    {
        private readonly long startedAtTimestamp = Stopwatch.GetTimestamp();
        private int importedCount;
        private bool succeeded;

        public void MarkSucceeded(int count)
        {
            importedCount = count;
            succeeded = true;
        }

        public void Dispose()
        {
            var elapsed = Stopwatch.GetElapsedTime(startedAtTimestamp);
            var outcome = succeeded ? "success" : "failure";
            var tags = new KeyValuePair<string, object?>("outcome", outcome);
            ImportOutcomes.Add(1, tags);
            ImportDuration.Record(elapsed.TotalMilliseconds, tags);

            if (!succeeded)
            {
                ImportFailures.Add(1, new KeyValuePair<string, object?>("operation", "confirm"));
                return;
            }

            ImportedTransactions.Add(importedCount);
            ImportRate.Record(
                importedCount / Math.Max(elapsed.TotalMinutes, 1d / 60_000),
                tags);
        }
    }

    public sealed class CoordinationMeasurement(ImportCoordinationOperation operation) : IDisposable
    {
        private readonly long startedAtTimestamp = Stopwatch.GetTimestamp();
        private string outcome = "failure";
        private bool completed;
        private bool disposed;

        public void MarkSucceeded(
            ImportCoordinationSuccessOutcome result = ImportCoordinationSuccessOutcome.Success)
        {
            outcome = SuccessOutcomeName(result);
            completed = true;
        }

        public void MarkFailed(ImportCoordinationError error)
        {
            outcome = OutcomeName(error);
            completed = true;
        }

        public void Dispose()
        {
            if (disposed)
            {
                return;
            }

            disposed = true;
            var finalOutcome = completed ? outcome : "failure";
            var tags = new KeyValuePair<string, object?>[]
            {
                new("operation", OperationName(operation)),
                new("outcome", finalOutcome),
            };
            CoordinationOutcomes.Add(1, tags);
            CoordinationDuration.Record(Stopwatch.GetElapsedTime(startedAtTimestamp).TotalMilliseconds, tags);
            if (finalOutcome != "success")
            {
                CoordinationFailures.Add(1, tags);
            }
        }
    }

    private static string OperationName(ImportCoordinationOperation operation) =>
        operation switch
        {
            ImportCoordinationOperation.Status => "status",
            ImportCoordinationOperation.End => "end",
            ImportCoordinationOperation.Claim => "claim",
            _ => "unknown",
        };

    private static string OutcomeName(ImportCoordinationError error) =>
        error switch
        {
            ImportCoordinationError.AccountNotFound => "account_not_found",
            ImportCoordinationError.ReviewNotFound => "review_not_found",
            ImportCoordinationError.ImportChanged => "import_changed",
            ImportCoordinationError.ImportExpired => "import_expired",
            ImportCoordinationError.ImportNotEndable => "import_not_endable",
            ImportCoordinationError.ImportEndedElsewhere => "import_ended_elsewhere",
            ImportCoordinationError.EndingIdentityUnavailable => "ending_identity_unavailable",
            ImportCoordinationError.ImportOutcomeUnknown => "import_outcome_unknown",
            _ => "failure",
        };

    private static string SuccessOutcomeName(ImportCoordinationSuccessOutcome outcome) =>
        outcome switch
        {
            ImportCoordinationSuccessOutcome.Success => "success",
            ImportCoordinationSuccessOutcome.Available => "available",
            ImportCoordinationSuccessOutcome.Blocked => "blocked",
            _ => "success",
        };
}

public enum ImportCoordinationOperation
{
    Status,
    End,
    Claim,
}

public enum ImportCoordinationSuccessOutcome
{
    Success,
    Available,
    Blocked,
}

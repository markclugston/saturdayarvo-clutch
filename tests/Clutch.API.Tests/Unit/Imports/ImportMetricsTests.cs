using System.Diagnostics.Metrics;
using Clutch.API.Application.Imports;

namespace Clutch.API.Tests.Unit.Imports;

public sealed class ImportMetricsTests
{
    [Fact]
    public void Import_metrics_emit_outcomes_duration_transaction_count_and_rate()
    {
        var measurements = new Dictionary<string, List<double>>(StringComparer.Ordinal);
        using var listener = new MeterListener();
        listener.InstrumentPublished = (instrument, meterListener) =>
        {
            if (instrument.Meter.Name == ImportMetrics.MeterName)
            {
                meterListener.EnableMeasurementEvents(instrument);
            }
        };
        listener.SetMeasurementEventCallback<long>((instrument, value, _, _) =>
        {
            AddMeasurement(measurements, instrument.Name, value);
        });
        listener.SetMeasurementEventCallback<double>((instrument, value, _, _) =>
        {
            AddMeasurement(measurements, instrument.Name, value);
        });
        listener.Start();

        using (var successfulImport = ImportMetrics.StartImport())
        {
            successfulImport.MarkSucceeded(2);
        }

        using (ImportMetrics.StartImport())
        {
        }

        Assert.Contains("clutch.import.outcomes", measurements.Keys);
        Assert.Contains("clutch.import.failures", measurements.Keys);
        Assert.Contains("clutch.import.transactions", measurements.Keys);
        Assert.Contains("clutch.import.duration", measurements.Keys);
        Assert.Contains("clutch.import.transactions_per_minute", measurements.Keys);
        Assert.Equal(2, measurements["clutch.import.outcomes"].Count);
        Assert.Contains(2, measurements["clutch.import.transactions"]);
    }

    [Theory]
    [InlineData("success", false)]
    [InlineData("name_taken", false)]
    [InlineData("failed", true)]
    public void Configuration_create_metrics_emit_outcome_and_duration(string outcome, bool isFailure)
    {
        var measurements = Capture(() => ImportMetrics.RecordConfigurationCreate(
            outcome,
            ImportMetrics.StartConfigurationOperation()));

        AssertConfigurationOperation(measurements, "configuration_create", outcome, isFailure);
    }

    [Theory]
    [InlineData("success", false)]
    [InlineData("not_found", false)]
    [InlineData("system", false)]
    [InlineData("failed", true)]
    public void Configuration_delete_metrics_emit_outcome_and_duration(string outcome, bool isFailure)
    {
        var measurements = Capture(() => ImportMetrics.RecordConfigurationDelete(
            outcome,
            ImportMetrics.StartConfigurationOperation()));

        AssertConfigurationOperation(measurements, "configuration_delete", outcome, isFailure);
    }

    [Theory]
    [InlineData("success", false)]
    [InlineData("unchanged", false)]
    [InlineData("name_taken", false)]
    [InlineData("changed", false)]
    [InlineData("not_found", false)]
    [InlineData("rolled_back", false)]
    [InlineData("failed", true)]
    public void Configuration_update_metrics_emit_outcome_and_duration(string outcome, bool isFailure)
    {
        var measurements = Capture(() => ImportMetrics.RecordConfigurationUpdate(
            outcome,
            ImportMetrics.StartConfigurationOperation()));

        AssertConfigurationOperation(measurements, "configuration_update", outcome, isFailure);
    }

    private static void AssertConfigurationOperation(
        List<(string Name, string? Operation, string? Outcome, string[] TagKeys)> measurements,
        string operation,
        string outcome,
        bool isFailure)
    {
        // Other tests record on the same meter in parallel, so only this operation is asserted.
        Assert.Contains(measurements, item =>
            item.Name == $"clutch.import.{operation}.outcomes" && item.Outcome == outcome);
        Assert.Contains(measurements, item =>
            item.Name == $"clutch.import.{operation}.duration" && item.Outcome == outcome);
        if (isFailure)
        {
            Assert.Contains(measurements, item =>
                item.Name == "clutch.import.failures" && item.Operation == operation);
        }

        Assert.All(
            measurements.Where(item => item.Name.StartsWith($"clutch.import.{operation}.", StringComparison.Ordinal)),
            item => Assert.Equal(["outcome"], item.TagKeys));
    }

    private static List<(string Name, string? Operation, string? Outcome, string[] TagKeys)> Capture(Action record)
    {
        var measurements = new System.Collections.Concurrent.ConcurrentQueue<(string, string?, string?, string[])>();
        using var listener = new MeterListener();
        listener.InstrumentPublished = (instrument, meterListener) =>
        {
            if (instrument.Meter.Name == ImportMetrics.MeterName)
            {
                meterListener.EnableMeasurementEvents(instrument);
            }
        };
        listener.SetMeasurementEventCallback<long>((instrument, _, tags, _) =>
            measurements.Enqueue(Observation(instrument.Name, tags)));
        listener.SetMeasurementEventCallback<double>((instrument, _, tags, _) =>
            measurements.Enqueue(Observation(instrument.Name, tags)));
        listener.Start();

        record();

        return measurements.ToList();
    }

    [Fact]
    public void Coordination_metrics_use_bounded_operations_and_outcomes()
    {
        var measurements = new List<(string Name, string? Operation, string? Outcome, string[] TagKeys)>();
        using var listener = new MeterListener();
        listener.InstrumentPublished = (instrument, meterListener) =>
        {
            if (instrument.Meter.Name == ImportMetrics.MeterName)
            {
                meterListener.EnableMeasurementEvents(instrument);
            }
        };
        listener.SetMeasurementEventCallback<long>((instrument, _, tags, _) =>
        {
            measurements.Add(Observation(instrument.Name, tags));
        });
        listener.SetMeasurementEventCallback<double>((instrument, _, tags, _) =>
        {
            measurements.Add(Observation(instrument.Name, tags));
        });
        listener.Start();

        using (var status = ImportMetrics.StartCoordination(ImportCoordinationOperation.Status))
        {
            status.MarkSucceeded(ImportCoordinationSuccessOutcome.Available);
        }

        using (var status = ImportMetrics.StartCoordination(ImportCoordinationOperation.Status))
        {
            status.MarkSucceeded(ImportCoordinationSuccessOutcome.Blocked);
        }

        using (var ending = ImportMetrics.StartCoordination(ImportCoordinationOperation.End))
        {
            ending.MarkFailed(ImportCoordinationError.ImportChanged);
        }

        using (ImportMetrics.StartCoordination(ImportCoordinationOperation.Claim))
        {
        }

        Assert.Contains(measurements, item =>
            item.Name == "clutch.import.coordination.outcomes"
            && item.Operation == "status"
            && item.Outcome == "available");
        Assert.Contains(measurements, item =>
            item.Name == "clutch.import.coordination.outcomes"
            && item.Operation == "status"
            && item.Outcome == "blocked");
        Assert.Contains(measurements, item =>
            item.Name == "clutch.import.coordination.outcomes"
            && item.Operation == "end"
            && item.Outcome == "import_changed");
        Assert.Contains(measurements, item =>
            item.Name == "clutch.import.coordination.outcomes"
            && item.Operation == "claim"
            && item.Outcome == "failure");
        Assert.Contains(measurements, item =>
            item.Name == "clutch.import.coordination.failures"
            && item.Operation == "end"
            && item.Outcome == "import_changed");
        Assert.Contains(measurements, item =>
            item.Name == "clutch.import.coordination.duration"
            && item.Operation == "status");
        var coordination = measurements
            .Where(item => item.Name.StartsWith("clutch.import.coordination.", StringComparison.Ordinal))
            .ToList();
        Assert.All(coordination.Where(item => item.Operation is not null), item =>
            Assert.Contains(item.Operation, new[] { "status", "end", "claim" }));
        Assert.All(coordination.Where(item => item.Outcome is not null), item =>
            Assert.Contains(item.Outcome, new[]
            {
                "success",
                "available",
                "blocked",
                "failure",
                "account_not_found",
                "review_not_found",
                "import_changed",
                "import_expired",
                "import_not_endable",
                "import_ended_elsewhere",
                "ending_identity_unavailable",
                "import_outcome_unknown",
            }));
        Assert.All(coordination, item =>
            Assert.All(item.TagKeys, key => Assert.Contains(key, new[] { "operation", "outcome" })));
    }

    private static (string Name, string? Operation, string? Outcome, string[] TagKeys) Observation(
        string name,
        ReadOnlySpan<KeyValuePair<string, object?>> tags)
    {
        string? operation = null;
        string? outcome = null;
        var tagKeys = new List<string>(tags.Length);
        foreach (var tag in tags)
        {
            tagKeys.Add(tag.Key);
            if (tag.Key == "operation")
            {
                operation = tag.Value?.ToString();
            }
            else if (tag.Key == "outcome")
            {
                outcome = tag.Value?.ToString();
            }
        }

        return (name, operation, outcome, tagKeys.ToArray());
    }

    private static void AddMeasurement(
        IDictionary<string, List<double>> measurements,
        string name,
        double value)
    {
        if (!measurements.TryGetValue(name, out var values))
        {
            values = [];
            measurements.Add(name, values);
        }

        values.Add(value);
    }
}

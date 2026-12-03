using System.Diagnostics.Metrics;
using Clutch.API.Application.Accounts;

namespace Clutch.API.Tests.Unit.Accounts;

public sealed class AccountMetricsTests
{
    [Fact]
    public void Delete_records_a_counter_and_duration_with_only_the_outcome_tag()
    {
        var measurements = new List<(string Name, Dictionary<string, object?> Tags)>();
        var thread = Environment.CurrentManagedThreadId;
        using var listener = new MeterListener();
        listener.InstrumentPublished = (instrument, meterListener) =>
        {
            if (instrument.Meter.Name == "Clutch.API.Accounts")
            {
                meterListener.EnableMeasurementEvents(instrument);
            }
        };
        // Other tests record on the same static meter from other threads.
        void Capture(Instrument instrument, ReadOnlySpan<KeyValuePair<string, object?>> tags)
        {
            if (Environment.CurrentManagedThreadId == thread)
            {
                measurements.Add((instrument.Name, tags.ToArray().ToDictionary(tag => tag.Key, tag => tag.Value)));
            }
        }

        listener.SetMeasurementEventCallback<long>((instrument, _, tags, _) => Capture(instrument, tags));
        listener.SetMeasurementEventCallback<double>((instrument, _, tags, _) => Capture(instrument, tags));
        listener.Start();

        string[] outcomes = ["success", "not_found", "import_processing", "failure"];
        foreach (var outcome in outcomes)
        {
            AccountMetrics.RecordDelete(outcome, AccountMetrics.Start());
        }

        Assert.Equal("Clutch.API.Accounts", AccountMetrics.MeterName);
        Assert.Equal(
            outcomes.SelectMany(_ => new[] { "clutch.account.delete.outcomes", "clutch.account.delete.duration" }),
            measurements.Select(measurement => measurement.Name));
        Assert.All(measurements, measurement => Assert.Equal(["outcome"], measurement.Tags.Keys));
        Assert.Equal(
            outcomes.SelectMany(outcome => new object?[] { outcome, outcome }),
            measurements.Select(measurement => measurement.Tags["outcome"]));
    }
}

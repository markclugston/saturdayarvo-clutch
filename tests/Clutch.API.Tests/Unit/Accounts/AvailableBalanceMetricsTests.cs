using System.Diagnostics.Metrics;
using Clutch.API.Application.AvailableBalances;

namespace Clutch.API.Tests.Unit.Accounts;

public sealed class AvailableBalanceMetricsTests
{
    [Fact]
    public void Create_and_delete_record_a_counter_and_duration_with_only_the_outcome_tag()
    {
        var measurements = new List<(string Name, Dictionary<string, object?> Tags)>();
        var thread = Environment.CurrentManagedThreadId;
        using var listener = new MeterListener();
        listener.InstrumentPublished = (instrument, meterListener) =>
        {
            if (instrument.Meter.Name == "Clutch.API.AvailableBalances")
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

        AvailableBalanceMetrics.RecordCreate("success", AvailableBalanceMetrics.Start());
        AvailableBalanceMetrics.RecordDelete("not_found", AvailableBalanceMetrics.Start());

        Assert.Equal("Clutch.API.AvailableBalances", AvailableBalanceMetrics.MeterName);
        Assert.Equal(
            [
                "clutch.available_balance.create.outcomes", "clutch.available_balance.create.duration",
                "clutch.available_balance.delete.outcomes", "clutch.available_balance.delete.duration",
            ],
            measurements.Select(measurement => measurement.Name));
        Assert.All(measurements, measurement => Assert.Equal(["outcome"], measurement.Tags.Keys));
        Assert.Equal(
            ["success", "success", "not_found", "not_found"],
            measurements.Select(measurement => measurement.Tags["outcome"]));
    }
}

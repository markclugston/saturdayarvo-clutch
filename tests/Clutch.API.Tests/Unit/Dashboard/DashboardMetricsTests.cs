using System.Diagnostics.Metrics;
using Clutch.API.Application.Dashboard;

namespace Clutch.API.Tests.Unit.Dashboard;

public sealed class DashboardMetricsTests
{
    [Fact]
    public void Reads_record_a_counter_and_duration_with_only_an_outcome_tag()
    {
        var names = new List<string>();
        var tagKeys = new List<string>();
        using var listener = new MeterListener();
        listener.InstrumentPublished = (instrument, meterListener) =>
        {
            if (instrument.Meter.Name == "Clutch.API.Dashboard")
            {
                meterListener.EnableMeasurementEvents(instrument);
            }
        };
        listener.SetMeasurementEventCallback<long>((instrument, _, tags, _) =>
        {
            names.Add(instrument.Name);
            tagKeys.AddRange(tags.ToArray().Select(tag => tag.Key));
        });
        listener.SetMeasurementEventCallback<double>((instrument, _, tags, _) =>
        {
            names.Add(instrument.Name);
            tagKeys.AddRange(tags.ToArray().Select(tag => tag.Key));
        });
        listener.Start();

        DashboardMetrics.RecordCashDeltaRead("success", DashboardMetrics.Start());

        Assert.Equal("Clutch.API.Dashboard", DashboardMetrics.MeterName);
        Assert.Contains("clutch.dashboard.cash_delta.outcomes", names);
        Assert.Contains("clutch.dashboard.cash_delta.duration", names);
        Assert.All(tagKeys, key => Assert.Equal("outcome", key));
    }

    [Fact]
    public void Properties_reads_record_a_counter_and_duration_with_only_an_outcome_tag()
    {
        var names = new List<string>();
        var tagKeys = new List<string>();
        using var listener = new MeterListener();
        listener.InstrumentPublished = (instrument, meterListener) =>
        {
            if (instrument.Meter.Name == "Clutch.API.Dashboard")
            {
                meterListener.EnableMeasurementEvents(instrument);
            }
        };
        listener.SetMeasurementEventCallback<long>((instrument, _, tags, _) =>
        {
            names.Add(instrument.Name);
            tagKeys.AddRange(tags.ToArray().Select(tag => tag.Key));
        });
        listener.SetMeasurementEventCallback<double>((instrument, _, tags, _) =>
        {
            names.Add(instrument.Name);
            tagKeys.AddRange(tags.ToArray().Select(tag => tag.Key));
        });
        listener.Start();

        DashboardMetrics.RecordPropertiesRead("success", DashboardMetrics.Start());

        Assert.Contains("clutch.dashboard.properties.outcomes", names);
        Assert.Contains("clutch.dashboard.properties.duration", names);
        Assert.All(tagKeys, key => Assert.Equal("outcome", key));
    }
}

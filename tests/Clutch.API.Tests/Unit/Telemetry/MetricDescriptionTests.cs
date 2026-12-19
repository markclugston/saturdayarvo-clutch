using System.Diagnostics.Metrics;
using System.Reflection;
using System.Runtime.CompilerServices;
using Clutch.API.Application;

namespace Clutch.API.Tests.Unit.Telemetry;

public sealed class MetricDescriptionTests
{
    // The metrics that existed when descriptions became required, so broken discovery cannot pass.
    private const int MinimumInstrumentCount = 58;

    private static readonly IReadOnlyList<Instrument> Instruments = DiscoverInstruments();

    [Fact]
    public void Every_metric_has_a_description()
    {
        var undescribed = Instruments
            .Where(instrument => string.IsNullOrWhiteSpace(instrument.Description))
            .Select(instrument => instrument.Name)
            .Order()
            .ToArray();

        Assert.Empty(undescribed);
    }

    [Fact]
    public void Every_meter_is_exported_and_every_exported_meter_is_found()
    {
        var found = Instruments.Select(instrument => instrument.Meter.Name).Distinct().Order();

        Assert.Equal(TelemetryMeters.Names.Order(), found);
    }

    [Fact]
    public void Discovery_finds_every_metric() =>
        Assert.True(
            Instruments.Count >= MinimumInstrumentCount,
            $"Found {Instruments.Count} metrics; expected at least {MinimumInstrumentCount}.");

    [Fact]
    public void The_categorisation_meter_describes_relearns_and_the_reasons_of_075()
    {
        var categorisation = Instruments.Where(instrument => instrument.Meter.Name == "Clutch.API.Categorisation").ToList();

        Assert.Equal("1.1.0", categorisation[0].Meter.Version);
        var relearns = Assert.Single(categorisation, instrument => instrument.Name == "clutch.categorisation.relearns");
        Assert.Contains("outcome", relearns.Description);
        var started = Assert.Single(categorisation, instrument => instrument.Name == "clutch.categorisation.runs.started");
        Assert.Contains("relearn", started.Description);
        Assert.Contains("daily check", started.Description);
        var abstentions = Assert.Single(categorisation, instrument => instrument.Name == "clutch.categorisation.abstentions");
        Assert.Contains("more than one option", abstentions.Description);
        var changes = Assert.Single(categorisation, instrument => instrument.Name == "clutch.categorisation.changes");
        Assert.Contains("confidence", changes.Description);
    }

    [Fact]
    public void The_budget_meter_describes_the_note_saves_of_077()
    {
        var notes = Assert.Single(Instruments, instrument => instrument.Name == "clutch.budget_review.notes.outcomes");

        Assert.Equal("Clutch.API.BudgetReview", notes.Meter.Name);
        foreach (var outcome in new[] { "added", "edited", "removed", "conflict" })
        {
            Assert.Contains(outcome, notes.Description);
        }
    }

    private static List<Instrument> DiscoverInstruments()
    {
        var meterOwners = typeof(TelemetryMeters).Assembly.GetTypes()
            .Where(type => type
                .GetFields(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic)
                .Any(field => field.FieldType == typeof(Meter)));
        foreach (var type in meterOwners)
        {
            RuntimeHelpers.RunClassConstructor(type.TypeHandle);
        }

        // Start publishes every instrument that already exists.
        var instruments = new List<Instrument>();
        using var listener = new MeterListener();
        listener.InstrumentPublished = (instrument, _) =>
        {
            if (instrument.Meter.Name.StartsWith("Clutch.API.", StringComparison.Ordinal))
            {
                instruments.Add(instrument);
            }
        };
        listener.Start();

        return instruments;
    }
}

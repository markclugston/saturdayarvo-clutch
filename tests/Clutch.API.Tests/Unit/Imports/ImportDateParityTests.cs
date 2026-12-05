using System.Globalization;
using Clutch.API.Application.Imports;

namespace Clutch.API.Tests.Unit.Imports;

/// <summary>The date matching rules on the samples the browser tests also run.</summary>
public sealed class ImportDateParityTests
{
    private static readonly Sample[] Samples = ParitySamples.Read<Sample[]>("importDateSamples.json");

    public static TheoryData<int> Indexes => [.. Enumerable.Range(0, Samples.Length)];

    [Theory]
    [MemberData(nameof(Indexes))]
    public void The_server_reads_each_shared_sample_as_expected(int index)
    {
        var sample = Samples[index];

        var read = ImportDateFormat.TryParse(sample.Value, sample.Format, 2026, out var date);

        Assert.Equal(
            sample.Expected,
            read ? date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) : null);
    }

    private sealed record Sample(string Format, string Value, string? Expected);
}

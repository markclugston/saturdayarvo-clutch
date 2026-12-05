using System.Text;
using System.Text.Json;
using Clutch.API.Application.Imports;
using Clutch.API.Domain.Imports;
using Clutch.API.Infrastructure.Imports;

namespace Clutch.API.Tests.Unit.Imports;

/// <summary>The import content rules on the samples the browser tests also run.</summary>
public sealed class ImportContentParityTests
{
    private const string FileName = "importContentSamples.json";

    private static readonly IReadOnlyDictionary<string, Sample> Samples =
        ParitySamples.Read<Sample[]>(FileName).ToDictionary(sample => sample.Name);

    public static TheoryData<string> Names => [.. Samples.Keys];

    [Theory]
    [MemberData(nameof(Names))]
    public async Task The_server_gives_each_shared_sample_its_expected_outcome(string name)
    {
        var sample = Samples[name];
        var mapping = ImportMappingValidator.Parse(sample.Mapping.GetRawText()).Mapping;
        Assert.NotNull(mapping);
        var bytes = sample.Base64 is { } encoded
            ? Convert.FromBase64String(encoded)
            : Encoding.UTF8.GetBytes(sample.Text!);

        Outcome? outcome = null;
        try
        {
            await new CsvImportParser().ParseAsync(
                new MemoryStream(bytes),
                sample.Currency,
                mapping,
                new ImportLimits(1_000_000, sample.MaximumRows, 1),
                2026,
                CancellationToken.None);
        }
        catch (ImportValidationException exception)
        {
            outcome = new Outcome(exception.Code, exception.Message, exception.RowNumber, exception.Field);
        }

        Assert.Equal(sample.Expected, outcome);
    }

    private sealed record Sample(
        string Name,
        string Currency,
        int MaximumRows,
        JsonElement Mapping,
        string? Text,
        string? Base64,
        Outcome? Expected);

    private sealed record Outcome(string Code, string Message, int? RowNumber = null, string? Field = null);
}

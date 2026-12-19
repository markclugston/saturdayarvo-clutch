using Clutch.API.Domain.Budget;

namespace Clutch.API.Tests.Unit.Budget;

public sealed class TransactionNoteValidatorTests
{
    public static TheoryData<string, string?, int, string?> SampleCases()
    {
        var data = new TheoryData<string, string?, int, string?>();
        foreach (var sample in ParitySamples.Read<List<NoteSample>>("transactionNoteSamples.json"))
        {
            var text = sample.Input is null
                ? null
                : sample.Around + string.Concat(Enumerable.Repeat(sample.Input, sample.Repeat)) + sample.Around;
            data.Add(sample.Name, text, sample.Length, sample.Error);
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(SampleCases))]
    public void Matches_the_shared_samples(string name, string? text, int length, string? error)
    {
        Assert.NotNull(name);
        var result = TransactionNoteValidator.Validate(text);

        Assert.Equal(error, result.Error);
        Assert.Equal(length, result.Text.Length);
    }

    private sealed record NoteSample(string Name, string? Input, int Repeat, string? Around, int Length, string? Error);
}

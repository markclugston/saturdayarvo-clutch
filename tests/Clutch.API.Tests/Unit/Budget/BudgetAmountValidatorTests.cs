using Clutch.API.Domain.Budget;

namespace Clutch.API.Tests.Unit.Budget;

public sealed class BudgetAmountValidatorTests
{
    public static TheoryData<string, string?, string?> SampleCases()
    {
        var data = new TheoryData<string, string?, string?>();
        foreach (var sample in ParitySamples.Read<List<AmountSample>>("budgetAmountSamples.json"))
        {
            data.Add(sample.Name, sample.Input, sample.Error);
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(SampleCases))]
    public void Matches_the_shared_samples(string name, string? input, string? error)
    {
        Assert.NotNull(name);
        var result = BudgetAmountValidator.Validate(input);

        Assert.Equal(error, result.Error);
        Assert.Equal(error is null, result.Amount is not null);
    }

    [Fact]
    public void Returns_the_parsed_amount()
    {
        Assert.Equal(1600.5m, BudgetAmountValidator.Validate("1600.50").Amount);
        Assert.Equal(0m, BudgetAmountValidator.Validate("0").Amount);
    }

    private sealed record AmountSample(string Name, string? Input, string? Error);
}

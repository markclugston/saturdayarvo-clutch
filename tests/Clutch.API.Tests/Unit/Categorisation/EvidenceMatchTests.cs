using Clutch.API.Application.Categorisation;
using Clutch.API.Domain.Categorisation;
using Clutch.API.Domain.Transactions;

namespace Clutch.API.Tests.Unit.Categorisation;

public sealed class EvidenceMatchTests
{
    private static readonly Guid Gym = Guid.NewGuid();
    private static readonly Guid Fuel = Guid.NewGuid();

    private static (TransactionDirection, string?, LearningSignal) Signal(Guid id, Guid category, string key, string? merchant) =>
        (TransactionDirection.Outgoing, merchant,
            new LearningSignal(id, category, DateTimeOffset.UtcNow, new DateOnly(2026, 5, 1), key, 10m));

    [Fact]
    public void A_training_example_never_sees_its_own_signal()
    {
        var own = Guid.NewGuid();
        var other = Guid.NewGuid();
        var evidence = Evidence.FromSignals(
            [Signal(own, Gym, "SNAP FITNESS", null), Signal(other, Gym, "SNAP FITNESS", null)]);

        var match = evidence.Match(TransactionDirection.Outgoing, "SNAP FITNESS", null, exclude: own);

        Assert.Equal([other], match.Select(signal => signal.TransactionId).ToArray());
    }

    [Fact]
    public void The_match_holds_the_description_signals_and_the_nearest_merchant_set_with_signals()
    {
        var byDescription = Guid.NewGuid();
        var byMerchant = Guid.NewGuid();
        var evidence = Evidence.FromSignals(
        [
            Signal(byDescription, Gym, "COLES ALTONA", "COLES"),
            Signal(byMerchant, Fuel, "COLES NEWPORT", "COLES"),
            Signal(Guid.NewGuid(), Fuel, "AMPOL LARA", "AMPOL"),
        ]);

        var match = evidence.Match(TransactionDirection.Outgoing, "COLES ALTONA", "COLES");

        Assert.Equal(
            new[] { byDescription, byMerchant }.Order(),
            match.Select(signal => signal.TransactionId).Order());
    }

    private static PipelineDecision Decide(Evidence evidence, string merchant) =>
        evidence.Decide(TransactionDirection.Outgoing, merchant + " ELSEWHERE", merchant, new DateOnly(2026, 12, 1));

    private static Evidence With((TransactionDirection, string?, LearningSignal) signal, params string[] known) =>
        Evidence.FromSignals([signal], known.Append(signal.Item2!).ToHashSet(StringComparer.Ordinal));

    // 078 FR-003, FR-012: evidence and history under any spelling, at the confidence of the link used.
    [Theory]
    [InlineData("SHRI DURGA ENTERPR", "SHRI DURGA ENTERPR", 0.95)]
    [InlineData("SHRI DURGA ENTERPR", "SHRI DURGA ENTERPRIS", 0.90)]
    public void A_decision_counts_for_its_own_name_and_cut_spellings(string decided, string asked, double confidence)
    {
        var id = Guid.NewGuid();
        var evidence = With(Signal(id, Gym, "D", decided), asked);

        var decision = Decide(evidence, asked);

        Assert.Equal((Gym, AutomaticStage.Merchant), (decision.CategoryId, decision.Stage));
        Assert.Equal((decimal)confidence, decision.Confidence);
        Assert.Equal([id], evidence.Match(TransactionDirection.Outgoing, "X", asked).Select(item => item.TransactionId));
    }

    [Theory]
    [InlineData("MCDONALDS KANGAROO", "MCDONALDS GATE", "MCDONALDS")]
    [InlineData("ACME ENTERPR", "ACME ENTERPRIS ONA", "ACME ENTERPRIS")]
    public void A_family_reaches_its_names_and_their_spellings(string decided, string asked, string plain)
    {
        var decision = Decide(With(Signal(Guid.NewGuid(), Gym, "D", decided), asked, plain), asked);

        Assert.Equal((Gym, 0.90m), (decision.CategoryId, decision.Confidence));
    }

    // 078 Edge Cases: different word counts are not one merchant when only those two are seen.
    [Fact]
    public void Names_of_different_lengths_are_not_joined() =>
        Assert.True(Decide(With(Signal(Guid.NewGuid(), Gym, "D", "ACME ENTERPR"), "ACME ENTERPRIS ONA"), "ACME ENTERPRIS ONA")
            .PassesOn);

    [Fact]
    public void Spellings_that_disagree_are_not_certain()
    {
        var evidence = Evidence.FromSignals(
        [
            Signal(Guid.NewGuid(), Gym, "A", "SHRI DURGA ENTERPR"),
            Signal(Guid.NewGuid(), Fuel, "B", "SHRI DURGA ENTERPRIS"),
        ]);

        Assert.Equal(NotCertainKey.Merchant, Decide(evidence, "SHRI DURGA ENTERPR").NotCertain);
    }

    [Fact]
    public void Another_direction_is_not_matched() =>
        Assert.Empty(Evidence.FromSignals([Signal(Guid.NewGuid(), Gym, "REFUND", null)])
            .Match(TransactionDirection.Incoming, "REFUND", null));
}

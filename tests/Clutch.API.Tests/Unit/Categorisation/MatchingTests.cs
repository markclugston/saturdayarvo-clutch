using Clutch.API.Domain.Categorisation;
using Clutch.API.Domain.Transactions;

namespace Clutch.API.Tests.Unit.Categorisation;

public sealed class CategorisationPipelineTests
{
    private static readonly Guid Groceries = Guid.NewGuid();
    private static readonly Guid Garden = Guid.NewGuid();
    private static readonly DateOnly Today = new(2026, 12, 18);

    private static PipelineDecision Decide(
        string? merchant, LearningSignal[] description, IEnumerable<MerchantEvidence> evidence) =>
        CategorisationPipeline.Decide(merchant, description, evidence, Today);

    [Fact]
    public void Exact_evidence_decides_before_merchant_evidence()
    {
        var decision = Decide(
            "WOOLWORTHS",
            [Signal(Garden, "WOOLWORTHS ALTONA")],
            Merchant(Signal(Groceries, "WOOLWORTHS NEWPORT")));

        Assert.Equal(Garden, decision.CategoryId);
        Assert.Equal(AutomaticStage.Exact, decision.Stage);
    }

    [Fact]
    public void An_uncertain_description_still_tries_merchant_matching()
    {
        var decision = Decide(
            "WOOLWORTHS",
            [Signal(Garden, "X"), Signal(Groceries, "X")],
            Merchant(Signal(Groceries, "A")));

        Assert.Equal(AutomaticStage.Merchant, decision.Stage);
        Assert.Equal(Groceries, decision.CategoryId);
    }

    [Fact]
    public void An_uncertain_description_with_no_merchant_passes_on_to_step_3()
    {
        var decision = Decide(null, [Signal(Garden, "X"), Signal(Groceries, "X")], []);

        Assert.True(decision.PassesOn);
        Assert.Equal(NotCertainKey.Description, decision.NotCertain);
    }

    [Fact]
    public void An_uncertain_merchant_passes_on_to_step_3()
    {
        var decision = Decide(
            "BUNNINGS", [], Merchant(Signal(Garden, "A"), Signal(Groceries, "B")));

        Assert.True(decision.PassesOn);
        Assert.Equal(NotCertainKey.Merchant, decision.NotCertain);
    }

    [Fact]
    public void No_evidence_passes_on_without_a_reason()
    {
        var decision = Decide("BUNNINGS", [], []);

        Assert.True(decision.PassesOn);
        Assert.Null(decision.NotCertain);
    }

    [Fact]
    public void One_merchant_signal_is_enough()
    {
        var decision = Decide("W", [], Merchant(Signal(Groceries, "A")));

        Assert.Equal(AutomaticStage.Merchant, decision.Stage);
        Assert.Equal(Groceries, decision.CategoryId);
    }

    [Fact]
    public void The_nearest_name_with_a_decision_settles_it()
    {
        var decision = Decide(
            "COLES EXPRESS CAR",
            [],
            [
                new("COLES EXPRESS CAR", []),
                new("COLES EXPRESS", [Signal(Garden, "A")]),
                new("COLES", [Signal(Garden, "A"), Signal(Groceries, "B")]),
            ]);

        Assert.Equal(Garden, decision.CategoryId);
        Assert.Equal("COLES EXPRESS", decision.Merchant);
    }

    [Fact]
    public void A_family_runs_down_to_the_shortest_name_seen_by_itself()
    {
        var known = new HashSet<string> { "MCDONALDS", "CHEMIST KING" };

        Assert.Equal(["MCDONALDS GATE", "MCDONALDS"], MerchantFamily.Names("MCDONALDS GATE", known));
        Assert.Equal(["CHEMIST KING"], MerchantFamily.Names("CHEMIST KING", known));
        Assert.True(MerchantFamily.Includes("MCDONALDS", "MCDONALDS KANGAROO F"));
        Assert.False(MerchantFamily.Includes("MCDONALDS", "MCDONALDSON"));
    }

    [Fact]
    public void Transfer_payees_never_share_a_family()
    {
        Assert.Equal(
            ["TRANSFER JOHN SMITH"],
            MerchantFamily.Names("TRANSFER JOHN SMITH", new HashSet<string> { "TRANSFER JOHN" }));
        Assert.False(MerchantFamily.Includes("TRANSFER JOHN", "TRANSFER JOHN SMITH"));
    }

    [Fact]
    public void Without_a_merchant_one_signal_is_enough()
    {
        var decision = Decide(null, [Signal(Groceries, "P")], []);

        Assert.Equal(AutomaticStage.Exact, decision.Stage);
        Assert.Equal(Groceries, decision.CategoryId);
    }

    [Fact]
    public void Two_descriptions_with_no_merchant_never_share_merchant_evidence() =>
        Assert.True(Decide(
            null, [], Merchant(Signal(Groceries, "TRANSFER 1"), Signal(Groceries, "TRANSFER 2"))).PassesOn);

    private static MerchantEvidence[] Merchant(params LearningSignal[] signals) => [new("M", signals)];

    private static LearningSignal Signal(Guid category, string description) =>
        new(Guid.NewGuid(), category, DateTimeOffset.UtcNow, new DateOnly(2026, 11, 1), description, 10m);
}

using Clutch.API.Domain.Categorisation;
using Clutch.API.Domain.Transactions;

namespace Clutch.API.Tests.Unit.Categorisation;

public sealed class ConsensusTests
{
    private static readonly Guid Groceries = Guid.NewGuid();
    private static readonly Guid Household = Guid.NewGuid();

    [Fact]
    public void No_signals_is_no_evidence() => Assert.Null(Consensus.Of([]));

    [Fact]
    public void One_signal_is_evidence() => Assert.Equal(Groceries, Of(Groceries)!.CategoryId);

    [Fact]
    public void Fewer_than_five_signals_must_all_agree()
    {
        Assert.True(Of(Groceries, Household, Groceries)!.IsAmbiguous);
        Assert.Equal(Groceries, Of(Groceries, Groceries, Groceries)!.CategoryId);
    }

    [Fact]
    public void Four_of_the_five_latest_with_the_latest_agree_and_older_ones_do_not_block()
    {
        var result = Of(Groceries, Groceries, Household, Groceries, Groceries, Household, Household)!;

        Assert.Equal(Groceries, result.CategoryId);
        Assert.Equal((4, 5), (result.Agreeing, result.Considered));
    }

    [Fact]
    public void The_latest_decision_must_name_the_agreed_category()
    {
        Assert.True(Of(Household, Groceries, Groceries, Groceries, Groceries)!.IsAmbiguous);
        Assert.True(Of(Groceries, Groceries, Household, Household, Groceries)!.IsAmbiguous);
    }

    [Fact]
    public void Equal_decision_times_are_ordered_by_transaction_date()
    {
        var at = DateTimeOffset.UtcNow;
        LearningSignal[] signals =
        [
            new(Household, at, new DateOnly(2026, 1, 1), "A"),
            new(Groceries, at, new DateOnly(2026, 2, 1), "A"),
            new(Groceries, at, new DateOnly(2026, 3, 1), "A"),
            new(Groceries, at, new DateOnly(2026, 4, 1), "A"),
            new(Groceries, at, new DateOnly(2026, 5, 1), "A"),
        ];

        Assert.Equal(Groceries, Consensus.Of(signals)!.CategoryId);
    }

    // Latest decision first.
    private static ConsensusResult? Of(params Guid[] categories) =>
        Consensus.Of([.. categories.Select((category, index) => new LearningSignal(
            category,
            new DateTimeOffset(2026, 12, 1, 0, 0, 0, TimeSpan.Zero).AddMinutes(-index),
            new DateOnly(2026, 11, 1),
            "KEY"))]);
}

public sealed class CategorisationPipelineTests
{
    private static readonly Guid Groceries = Guid.NewGuid();
    private static readonly Guid Garden = Guid.NewGuid();

    [Fact]
    public void Exact_evidence_decides_before_merchant_evidence()
    {
        var decision = CategorisationPipeline.Decide(
            "WOOLWORTHS",
            [Signal(Garden, "WOOLWORTHS ALTONA")],
            Merchant(Signal(Groceries, "WOOLWORTHS NEWPORT")));

        Assert.Equal(Garden, decision.CategoryId);
        Assert.Equal(AutomaticStage.Exact, decision.Stage);
    }

    [Fact]
    public void An_ambiguous_description_stops_the_pipeline()
    {
        var decision = CategorisationPipeline.Decide(
            "WOOLWORTHS",
            [Signal(Garden, "X"), Signal(Groceries, "X")],
            Merchant(Signal(Groceries, "A")));

        Assert.Equal(AmbiguousKey.Description, decision.Ambiguous);
        Assert.False(decision.PassesOn);
    }

    [Fact]
    public void An_ambiguous_merchant_stops_the_pipeline()
    {
        var decision = CategorisationPipeline.Decide(
            "BUNNINGS", [], Merchant(Signal(Garden, "A"), Signal(Groceries, "B")));

        Assert.Equal(AmbiguousKey.Merchant, decision.Ambiguous);
        Assert.False(decision.PassesOn);
    }

    [Fact]
    public void One_merchant_signal_is_enough()
    {
        var decision = CategorisationPipeline.Decide("W", [], Merchant(Signal(Groceries, "A")));

        Assert.Equal(AutomaticStage.Merchant, decision.Stage);
        Assert.Equal(Groceries, decision.CategoryId);
    }

    [Fact]
    public void The_nearest_name_with_a_decision_settles_it()
    {
        var decision = CategorisationPipeline.Decide(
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
    public void Without_a_merchant_exact_matching_needs_three_signals()
    {
        Assert.True(CategorisationPipeline.Decide(null, [Signal(Groceries, "P")], []).PassesOn);
        Assert.True(CategorisationPipeline.Decide(null, [Signal(Groceries, "P"), Signal(Groceries, "P")], []).PassesOn);

        var decision = CategorisationPipeline.Decide(
            null, [Signal(Groceries, "P"), Signal(Groceries, "P"), Signal(Groceries, "P")], []);
        Assert.Equal(AutomaticStage.Exact, decision.Stage);
    }

    [Fact]
    public void Two_descriptions_with_no_merchant_never_share_merchant_evidence() =>
        Assert.True(CategorisationPipeline.Decide(
            null, [], Merchant(Signal(Groceries, "TRANSFER 1"), Signal(Groceries, "TRANSFER 2"))).PassesOn);

    private static MerchantEvidence[] Merchant(params LearningSignal[] signals) => [new("M", signals)];

    private static LearningSignal Signal(Guid category, string description) =>
        new(category, DateTimeOffset.UtcNow, new DateOnly(2026, 11, 1), description);
}

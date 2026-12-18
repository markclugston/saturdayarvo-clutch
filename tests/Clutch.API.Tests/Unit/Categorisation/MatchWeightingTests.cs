using Clutch.API.Domain.Categorisation;

namespace Clutch.API.Tests.Unit.Categorisation;

public sealed class MatchWeightingTests
{
    private static readonly Guid Rent = Guid.NewGuid();
    private static readonly Guid Bills = Guid.NewGuid();
    private static readonly Guid Gifts = Guid.NewGuid();

    [Fact]
    public void The_match_categories_are_weighted_up_and_the_result_sums_to_one()
    {
        var weighted = MatchWeighting.Apply(
            new Dictionary<Guid, double> { [Rent] = 0.4, [Gifts] = 0.6 },
            new HashSet<Guid> { Rent },
            new HashSet<Guid> { Rent, Gifts });

        // 0.4 × 2 = 0.8 against 0.6.
        Assert.Equal(0.8 / 1.4, weighted[Rent], 6);
        Assert.Equal(0.6 / 1.4, weighted[Gifts], 6);
        Assert.Equal(1d, weighted.Values.Sum(), 6);
    }

    [Fact]
    public void Ineligible_categories_are_left_out_and_the_rest_renormalised()
    {
        var weighted = MatchWeighting.Apply(
            new Dictionary<Guid, double> { [Rent] = 0.3, [Bills] = 0.3, [Gifts] = 0.4 },
            new HashSet<Guid> { Rent, Bills },
            new HashSet<Guid> { Rent, Bills });

        Assert.DoesNotContain(Gifts, weighted.Keys);
        Assert.Equal(0.5, weighted[Rent], 6);
        Assert.Equal(0.5, weighted[Bills], 6);
    }

    [Fact]
    public void A_category_outside_the_match_still_wins_when_it_has_the_highest_probability()
    {
        var weighted = MatchWeighting.Apply(
            new Dictionary<Guid, double> { [Rent] = 0.1, [Gifts] = 0.9 },
            new HashSet<Guid> { Rent },
            new HashSet<Guid> { Rent, Gifts });

        var best = MlActivation.Predict(weighted, new HashSet<Guid> { Rent, Gifts });

        Assert.Equal(Gifts, best!.Value.CategoryId);
        Assert.True(best.Value.Probability < 0.9);
    }

    [Fact]
    public void A_match_with_no_categories_changes_nothing_but_the_eligible_set()
    {
        var weighted = MatchWeighting.Apply(
            new Dictionary<Guid, double> { [Rent] = 0.25, [Gifts] = 0.75 },
            new HashSet<Guid>(),
            new HashSet<Guid> { Rent, Gifts });

        Assert.Equal(0.25, weighted[Rent], 6);
        Assert.Equal(0.75, weighted[Gifts], 6);
    }
}

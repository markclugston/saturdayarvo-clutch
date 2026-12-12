using Clutch.API.Domain.Budget;

namespace Clutch.API.Tests.Unit.Budget;

public sealed class MonthlyCategoryTotalsTests
{
    private static readonly Guid Food = Guid.NewGuid();
    private static readonly Guid Groceries = Guid.NewGuid();
    private static readonly Guid Produce = Guid.NewGuid();
    private static readonly Guid Dining = Guid.NewGuid();
    private static readonly Guid Home = Guid.NewGuid();

    private static readonly CategoryNodeRef[] Nodes =
    [
        new(Food, null),
        new(Groceries, Food),
        new(Produce, Groceries),
        new(Dining, Food),
        new(Home, null),
    ];

    [Fact]
    public void Rolls_own_spend_up_every_level()
    {
        var totals = MonthlyCategoryTotals.Compute(
            Nodes,
            new Dictionary<Guid, OwnSpend>
            {
                [Food] = new(10m, 1),
                [Groceries] = new(100m, 2),
                [Produce] = new(25.5m, 3),
                [Dining] = new(40m, 1),
            });

        Assert.Equal(new CategoryTotal(10m, 1, 175.5m, 7), totals[Food]);
        Assert.Equal(new CategoryTotal(100m, 2, 125.5m, 5), totals[Groceries]);
        Assert.Equal(new CategoryTotal(25.5m, 3, 25.5m, 3), totals[Produce]);
        Assert.Equal(new CategoryTotal(40m, 1, 40m, 1), totals[Dining]);
    }

    [Fact]
    public void Lists_every_node_including_zero_totals()
    {
        var totals = MonthlyCategoryTotals.Compute(Nodes, new Dictionary<Guid, OwnSpend>());

        Assert.Equal(Nodes.Length, totals.Count);
        Assert.Equal(new CategoryTotal(0m, 0, 0m, 0), totals[Home]);
    }

    [Fact]
    public void Ignores_spend_for_unknown_nodes_and_keeps_top_level_sum_consistent()
    {
        var totals = MonthlyCategoryTotals.Compute(
            Nodes,
            new Dictionary<Guid, OwnSpend>
            {
                [Groceries] = new(50m, 1),
                [Home] = new(70m, 2),
                [Guid.NewGuid()] = new(999m, 9),
            });

        Assert.Equal(120m, totals[Food].Total + totals[Home].Total);
        Assert.Equal(3, totals[Food].Count + totals[Home].Count);
    }
}

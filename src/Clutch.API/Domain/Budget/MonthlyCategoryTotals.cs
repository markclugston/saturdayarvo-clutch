namespace Clutch.API.Domain.Budget;

public sealed record CategoryNodeRef(Guid Id, Guid? ParentId);

public sealed record OwnSpend(decimal Total, int Count);

public sealed record CategoryTotal(decimal OwnTotal, int OwnCount, decimal Total, int Count);

/// <summary>Rolls each category's own outgoing spend up the tree (every depth).</summary>
public static class MonthlyCategoryTotals
{
    public static IReadOnlyDictionary<Guid, CategoryTotal> Compute(
        IReadOnlyList<CategoryNodeRef> nodes,
        IReadOnlyDictionary<Guid, OwnSpend> ownSpend)
    {
        var parents = nodes.ToDictionary(node => node.Id, node => node.ParentId);
        var rolledTotal = nodes.ToDictionary(node => node.Id, _ => 0m);
        var rolledCount = nodes.ToDictionary(node => node.Id, _ => 0);

        foreach (var node in nodes)
        {
            if (!ownSpend.TryGetValue(node.Id, out var spend))
            {
                continue;
            }

            // Walk up to the root; a node's ancestors all include its own spend.
            Guid? current = node.Id;
            while (current is { } id && parents.ContainsKey(id))
            {
                rolledTotal[id] += spend.Total;
                rolledCount[id] += spend.Count;
                current = parents[id];
            }
        }

        return nodes.ToDictionary(
            node => node.Id,
            node =>
            {
                var own = ownSpend.GetValueOrDefault(node.Id) ?? new OwnSpend(0m, 0);
                return new CategoryTotal(own.Total, own.Count, rolledTotal[node.Id], rolledCount[node.Id]);
            });
    }
}

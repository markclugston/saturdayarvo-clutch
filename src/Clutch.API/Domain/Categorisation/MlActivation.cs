using Clutch.API.Domain.Transactions;

namespace Clutch.API.Domain.Categorisation;

/// <summary>Whether ML is active, and the categories it may predict in each direction.</summary>
public sealed record MlEligibility(
    bool IsActive,
    IReadOnlyDictionary<TransactionDirection, IReadOnlySet<Guid>> Categories)
{
    private static readonly IReadOnlySet<Guid> None = new HashSet<Guid>();

    public IReadOnlySet<Guid> For(TransactionDirection direction) =>
        Categories.GetValueOrDefault(direction, None);
}

public static class MlActivation
{
    public static MlEligibility Evaluate(IReadOnlyCollection<(TransactionDirection Direction, Guid CategoryId)> signals)
    {
        var active = signals.Count >= CategorisationSettings.MlMinimumSignals
            && signals.GroupBy(signal => signal.CategoryId)
                .Count(group => group.Count() >= CategorisationSettings.MlCategoryMinimumSignals)
                >= CategorisationSettings.MlMinimumCategories;
        var eligible = signals
            .GroupBy(signal => signal.Direction)
            .ToDictionary(
                direction => direction.Key,
                direction => (IReadOnlySet<Guid>)direction
                    .GroupBy(signal => signal.CategoryId)
                    .Where(group => group.Count() >= CategorisationSettings.MlCategoryMinimumSignals)
                    .Select(group => group.Key)
                    .ToHashSet());
        return new MlEligibility(active, eligible);
    }

    /// <summary>
    /// The most probable eligible category. Probabilities are left as the model gave them, so
    /// removing classes never raises confidence (research R6).
    /// </summary>
    public static (Guid CategoryId, double Probability)? Predict(
        IReadOnlyDictionary<Guid, double> probabilities,
        IReadOnlySet<Guid> eligible)
    {
        (Guid CategoryId, double Probability)? best = null;
        foreach (var (category, probability) in probabilities)
        {
            if (eligible.Contains(category) && (best is null || probability > best.Value.Probability))
            {
                best = (category, probability);
            }
        }

        return best;
    }
}

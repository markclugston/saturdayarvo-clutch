namespace Clutch.API.Domain.Categorisation;

public static class MatchWeighting
{
    /// <summary>
    /// Weights up the categories the match's learning signals name and renormalises over the
    /// eligible categories, so the result sums to 1 and is the confidence shown (FR-010).
    /// </summary>
    public static IReadOnlyDictionary<Guid, double> Apply(
        IReadOnlyDictionary<Guid, double> probabilities,
        IReadOnlySet<Guid> matchCategories,
        IReadOnlySet<Guid> eligible)
    {
        var weighted = new Dictionary<Guid, double>();
        foreach (var (category, probability) in probabilities)
        {
            if (!eligible.Contains(category))
            {
                continue;
            }

            weighted[category] = matchCategories.Contains(category)
                ? probability * CategorisationSettings.MlMatchCategoryWeight
                : probability;
        }

        var total = weighted.Values.Sum();
        if (total <= 0)
        {
            return weighted;
        }

        foreach (var category in weighted.Keys.ToList())
        {
            weighted[category] /= total;
        }

        return weighted;
    }
}

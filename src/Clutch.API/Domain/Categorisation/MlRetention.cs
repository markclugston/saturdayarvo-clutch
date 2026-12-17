namespace Clutch.API.Domain.Categorisation;

public static class MlRetention
{
    /// <summary>
    /// The category an ML-categorised or unallocated transaction should now hold; null is
    /// Unallocated (FR-030, FR-036). <paramref name="current"/> is the ML category held, if any.
    /// </summary>
    public static Guid? Decide(
        Guid? current,
        IReadOnlyDictionary<Guid, double> probabilities,
        IReadOnlySet<Guid> eligible,
        double applyThreshold)
    {
        if (current is { } held
            && eligible.Contains(held)
            && probabilities.GetValueOrDefault(held) >= CategorisationSettings.MlRetentionConfidence)
        {
            return held;
        }

        return MlActivation.Predict(probabilities, eligible) is { } prediction
            && prediction.Probability >= applyThreshold
            ? prediction.CategoryId
            : null;
    }
}

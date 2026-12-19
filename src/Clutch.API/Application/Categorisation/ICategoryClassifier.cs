using Clutch.API.Domain.Categorisation;
using Clutch.API.Domain.Transactions;

namespace Clutch.API.Application.Categorisation;

/// <summary>
/// The only features a model sees (074 FR-032, 075 FR-010): the transaction, its date, and the
/// learning signals of its match (none when it has no match).
/// </summary>
public sealed record CategoryFeatures(
    string DescriptionKey,
    string? MerchantKey,
    TransactionDirection Direction,
    Guid AccountId,
    decimal Amount,
    DateOnly? TransactionDate = null,
    IReadOnlyList<LearningSignal>? History = null);

/// <param name="IsExactMatch">Allocated by the exact description match, not by hand (078 FR-008).</param>
public sealed record TrainingExample(
    CategoryFeatures Features,
    Guid CategoryId,
    float Weight,
    bool IsExactMatch = false);

public interface ICategoryModel
{
    /// <summary>For each input, the probability of every category the model knows.</summary>
    IReadOnlyList<IReadOnlyDictionary<Guid, double>> Score(IReadOnlyList<CategoryFeatures> features);
}

public interface ICategoryClassifier
{
    /// <summary>The feature pipeline and merchant rules version a stored model was built with.</summary>
    int FormatVersion { get; }

    /// <summary>Trains on examples of at least two categories.</summary>
    byte[] Train(IReadOnlyList<TrainingExample> examples, CancellationToken cancellationToken);

    /// <summary>Throws when the bytes are not a usable model.</summary>
    ICategoryModel Load(byte[] model);
}

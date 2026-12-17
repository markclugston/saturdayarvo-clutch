using Clutch.API.Domain.Transactions;

namespace Clutch.API.Application.Categorisation;

/// <summary>The only features a model sees (FR-032).</summary>
public sealed record CategoryFeatures(
    string DescriptionKey,
    string? MerchantKey,
    TransactionDirection Direction,
    Guid AccountId,
    decimal Amount);

public sealed record TrainingExample(CategoryFeatures Features, Guid CategoryId, float Weight);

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

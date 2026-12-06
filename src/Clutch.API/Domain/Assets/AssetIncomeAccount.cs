namespace Clutch.API.Domain.Assets;

// Immutable: a changed list replaces the asset's rows.
public sealed class AssetIncomeAccount
{
    public const int MaximumDescriptions = 5;

    private readonly List<AssetIncomeAccountDescription> descriptions = [];

    private AssetIncomeAccount()
    {
    }

    public AssetIncomeAccount(Guid assetId, Guid accountId, int position, IEnumerable<string> descriptionTexts)
    {
        Id = Guid.NewGuid();
        AssetId = assetId;
        AccountId = accountId;
        Position = position;
        descriptions.AddRange(descriptionTexts.Select(
            (description, index) => new AssetIncomeAccountDescription(Id, description, index)));
    }

    public Guid Id { get; private set; }

    public Guid AssetId { get; private set; }

    public Guid AccountId { get; private set; }

    /// <summary>The order of entry, from 0.</summary>
    public int Position { get; private set; }

    /// <summary>In no particular order: <see cref="OrderedDescriptions"/> sorts them.</summary>
    public IReadOnlyList<AssetIncomeAccountDescription> Descriptions => descriptions;

    public IReadOnlyList<string> OrderedDescriptions() =>
        descriptions.OrderBy(item => item.Position).Select(item => item.Description).ToList();
}

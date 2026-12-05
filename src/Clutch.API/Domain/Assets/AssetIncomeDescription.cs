namespace Clutch.API.Domain.Assets;

// Immutable: a changed list replaces the asset's rows.
public sealed class AssetIncomeDescription
{
    public const int MaximumLength = 100;

    private AssetIncomeDescription()
    {
    }

    public AssetIncomeDescription(Guid assetId, string description, int position)
    {
        Id = Guid.NewGuid();
        AssetId = assetId;
        Description = description;
        DescriptionKey = Shared.NameKey.For(description);
        Position = position;
    }

    public Guid Id { get; private set; }

    public Guid AssetId { get; private set; }

    public string Description { get; private set; } = string.Empty;

    /// <summary>What no two of an asset's descriptions may share: see <see cref="Shared.NameKey"/>.</summary>
    public string DescriptionKey { get; private set; } = string.Empty;

    /// <summary>The order of entry, from 0.</summary>
    public int Position { get; private set; }
}

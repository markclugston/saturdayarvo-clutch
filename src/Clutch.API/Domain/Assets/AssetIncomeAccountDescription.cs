namespace Clutch.API.Domain.Assets;

public sealed class AssetIncomeAccountDescription
{
    public const int MaximumLength = 100;

    private AssetIncomeAccountDescription()
    {
    }

    public AssetIncomeAccountDescription(Guid assetIncomeAccountId, string description, int position)
    {
        Id = Guid.NewGuid();
        AssetIncomeAccountId = assetIncomeAccountId;
        Description = description;
        DescriptionKey = Shared.NameKey.For(description);
        Position = position;
    }

    public Guid Id { get; private set; }

    public Guid AssetIncomeAccountId { get; private set; }

    public string Description { get; private set; } = string.Empty;

    /// <summary>What no two of an income account's descriptions may share: see <see cref="Shared.NameKey"/>.</summary>
    public string DescriptionKey { get; private set; } = string.Empty;

    /// <summary>The order of entry within the account, from 0.</summary>
    public int Position { get; private set; }
}

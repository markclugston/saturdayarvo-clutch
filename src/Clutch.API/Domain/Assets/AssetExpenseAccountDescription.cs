namespace Clutch.API.Domain.Assets;

public sealed class AssetExpenseAccountDescription
{
    private AssetExpenseAccountDescription()
    {
    }

    public AssetExpenseAccountDescription(Guid assetExpenseAccountId, string description, int position)
    {
        Id = Guid.NewGuid();
        AssetExpenseAccountId = assetExpenseAccountId;
        Description = description;
        DescriptionKey = Shared.NameKey.For(description);
        Position = position;
    }

    public Guid Id { get; private set; }

    public Guid AssetExpenseAccountId { get; private set; }

    public string Description { get; private set; } = string.Empty;

    /// <summary>What no two of an expense account's descriptions may share: see <see cref="Shared.NameKey"/>.</summary>
    public string DescriptionKey { get; private set; } = string.Empty;

    /// <summary>The order of entry within the account, from 0.</summary>
    public int Position { get; private set; }
}

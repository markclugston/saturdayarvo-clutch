namespace Clutch.API.Domain.Assets;

// Immutable: a changed list replaces the asset's rows.
public sealed class AssetExpenseAccount
{
    private AssetExpenseAccount()
    {
    }

    public AssetExpenseAccount(Guid assetId, Guid accountId, int position)
    {
        Id = Guid.NewGuid();
        AssetId = assetId;
        AccountId = accountId;
        Position = position;
    }

    public Guid Id { get; private set; }

    public Guid AssetId { get; private set; }

    public Guid AccountId { get; private set; }

    /// <summary>The order of entry, from 0.</summary>
    public int Position { get; private set; }
}

namespace Clutch.API.Domain.Assets;

public sealed class Asset
{
    public const int MaximumNameLength = 100;
    public const int MaximumDescriptionLength = 500;
    public const string CurrencyFixedMessage = "The currency cannot be changed";

    public const int MaximumIncomeDescriptions = 20;

    private readonly List<AssetValuation> valuations = [];
    private readonly List<AssetIncomeDescription> incomeDescriptions = [];

    private Asset()
    {
    }

    public Guid Id { get; private set; }

    public string OwnerUserId { get; private set; } = string.Empty;

    public string Name { get; private set; } = string.Empty;

    /// <summary>What no two of an owner's assets may share: see <see cref="Shared.NameKey"/>.</summary>
    public string NameKey { get; private set; } = string.Empty;

    public string? Description { get; private set; }

    public string CurrencyCode { get; private set; } = string.Empty;

    public DateTimeOffset CreatedAtUtc { get; private set; }

    // Lease pointer to the active AssetEdit; changed only by conditional updates.
    public Guid? ActiveEditId { get; private set; }

    public IReadOnlyList<AssetValuation> Valuations => valuations;

    public Guid? IncomeAccountId { get; private set; }

    public Guid? ExpenseAccountId { get; private set; }

    /// <summary>In no particular order: <see cref="OrderedIncomeDescriptions"/> sorts them.</summary>
    public IReadOnlyList<AssetIncomeDescription> IncomeDescriptions => incomeDescriptions;

    // Builds an asset from values already checked by AssetValidator.
    public static Asset Create(string ownerUserId, ValidAsset values, DateTimeOffset createdAtUtc)
    {
        var asset = new Asset
        {
            Id = Guid.NewGuid(),
            OwnerUserId = ownerUserId,
            CreatedAtUtc = createdAtUtc,
            // Chosen once: nothing changes an asset's currency after this (029 FR-007).
            CurrencyCode = values.Currency.Code,
        };
        asset.Update(values);
        foreach (var valuation in values.Valuations)
        {
            asset.AddValuation(valuation.Value, valuation.ValuationDate);
        }

        return asset;
    }

    public void Update(ValidAsset values)
    {
        Name = values.Name;
        NameKey = Shared.NameKey.For(values.Name);
        Description = values.Description;
    }

    // Replaces all three rules. An unchanged list of descriptions keeps its rows.
    public void SetCashFlowRules(ValidCashFlowRules rules)
    {
        IncomeAccountId = rules.IncomeAccountId;
        ExpenseAccountId = rules.ExpenseAccountId;
        if (OrderedIncomeDescriptions().SequenceEqual(rules.IncomeDescriptions, StringComparer.Ordinal))
        {
            return;
        }

        incomeDescriptions.Clear();
        incomeDescriptions.AddRange(rules.IncomeDescriptions.Select(
            (description, position) => new AssetIncomeDescription(Id, description, position)));
    }

    public IReadOnlyList<string> OrderedIncomeDescriptions() =>
        incomeDescriptions.OrderBy(item => item.Position).Select(item => item.Description).ToList();

    public AssetValuation AddValuation(decimal value, DateOnly valuationDate)
    {
        var valuation = new AssetValuation(Id, value, valuationDate);
        valuations.Add(valuation);
        return valuation;
    }

    public void RemoveValuation(AssetValuation valuation) => valuations.Remove(valuation);
}

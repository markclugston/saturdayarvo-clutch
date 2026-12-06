namespace Clutch.API.Domain.Assets;

public sealed class Asset
{
    public const int MaximumNameLength = 100;
    public const int MaximumDescriptionLength = 500;
    public const string CurrencyFixedMessage = "The currency cannot be changed";

    public const int MaximumIncomeAccounts = 5;
    public const int MaximumExpenseAccounts = 5;

    // Shared by income and expense account descriptions (specs/057-expense-descriptions/data-model.md).
    public const int MaximumAccountDescriptions = 5;
    public const int MaximumAccountDescriptionLength = 100;

    private readonly List<AssetValuation> valuations = [];
    private readonly List<AssetIncomeAccount> incomeAccounts = [];
    private readonly List<AssetExpenseAccount> expenseAccounts = [];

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

    /// <summary>In no particular order: <see cref="OrderedIncomeAccounts"/> sorts them.</summary>
    public IReadOnlyList<AssetIncomeAccount> IncomeAccounts => incomeAccounts;

    /// <summary>In no particular order: <see cref="OrderedExpenseAccounts"/> sorts them.</summary>
    public IReadOnlyList<AssetExpenseAccount> ExpenseAccounts => expenseAccounts;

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

    // Replaces both lists. An unchanged list keeps its rows.
    public void SetCashFlowRules(ValidCashFlowRules rules)
    {
        if (!SameIncomeAccounts(rules.IncomeAccounts))
        {
            incomeAccounts.Clear();
            incomeAccounts.AddRange(rules.IncomeAccounts.Select(
                (entry, position) => new AssetIncomeAccount(Id, entry.AccountId, position, entry.Descriptions)));
        }

        if (!SameExpenseAccounts(rules.ExpenseAccounts))
        {
            expenseAccounts.Clear();
            expenseAccounts.AddRange(rules.ExpenseAccounts.Select(
                (entry, position) => new AssetExpenseAccount(Id, entry.AccountId, position, entry.Descriptions)));
        }
    }

    public IReadOnlyList<AssetIncomeAccount> OrderedIncomeAccounts() =>
        incomeAccounts.OrderBy(entry => entry.Position).ToList();

    public IReadOnlyList<AssetExpenseAccount> OrderedExpenseAccounts() =>
        expenseAccounts.OrderBy(entry => entry.Position).ToList();

    private bool SameIncomeAccounts(IReadOnlyList<ValidIncomeAccount> entries)
    {
        var stored = OrderedIncomeAccounts();
        return stored.Count == entries.Count
            && stored.Zip(entries).All(pair => pair.First.AccountId == pair.Second.AccountId
                && pair.First.OrderedDescriptions().SequenceEqual(pair.Second.Descriptions, StringComparer.Ordinal));
    }

    private bool SameExpenseAccounts(IReadOnlyList<ValidExpenseAccount> entries)
    {
        var stored = OrderedExpenseAccounts();
        return stored.Count == entries.Count
            && stored.Zip(entries).All(pair => pair.First.AccountId == pair.Second.AccountId
                && pair.First.OrderedDescriptions().SequenceEqual(pair.Second.Descriptions, StringComparer.Ordinal));
    }

    public AssetValuation AddValuation(decimal value, DateOnly valuationDate)
    {
        var valuation = new AssetValuation(Id, value, valuationDate);
        valuations.Add(valuation);
        return valuation;
    }

    public void RemoveValuation(AssetValuation valuation) => valuations.Remove(valuation);
}

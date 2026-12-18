using Clutch.API.Domain.Accounts;
using Clutch.API.Domain.Categorisation;
using Clutch.API.Domain.Shared;

namespace Clutch.API.Domain.Transactions;

public enum TransactionDirection
{
    Incoming,
    Outgoing,
}

public enum AllocationSource
{
    Manual,
    Automatic,
}

public enum AutomaticStage
{
    Exact,
    Merchant,
    Ml,
}

public sealed class Transaction
{
    private Transaction()
    {
    }

    private Transaction(
        Guid accountId,
        DateOnly transactionDate,
        string description,
        decimal amount,
        TransactionDirection direction,
        decimal? balance,
        int sequence,
        DateTimeOffset createdAtUtc)
    {
        Id = Guid.NewGuid();
        AccountId = accountId;
        TransactionDate = transactionDate;
        Description = description.Trim();
        Amount = amount;
        Direction = direction;
        Balance = balance;
        Sequence = sequence;
        CreatedAtUtc = createdAtUtc;
        SetKeys(
            Categorisation.DescriptionKey.For(Description),
            Categorisation.MerchantKey.For(Description),
            MerchantRules.Current.Version);
    }

    public Guid Id { get; private set; }

    public Guid AccountId { get; private set; }

    public DateOnly TransactionDate { get; private set; }

    public string Description { get; private set; } = string.Empty;

    public decimal Amount { get; private set; }

    public TransactionDirection Direction { get; private set; }

    public decimal? Balance { get; private set; }

    /// <summary>
    /// Chronological position among the account's transactions on <see cref="TransactionDate"/>
    /// (1 = earliest). Unique per account and date; gaps are allowed. Set only at creation.
    /// </summary>
    public int Sequence { get; private set; }

    public DateTimeOffset CreatedAtUtc { get; private set; }

    /// <summary>The category node the transaction is allocated to; null is Unallocated.</summary>
    public Guid? CategoryNodeId { get; private set; }

    /// <summary>Who made the current allocation; null when unallocated by the user or never allocated.</summary>
    public AllocationSource? AllocationSource { get; private set; }

    /// <summary>The stage that made an automatic allocation.</summary>
    public AutomaticStage? AutomaticStage { get; private set; }

    /// <summary>
    /// How sure the engine was (0 to 1): 1 for stages 1 and 2, the weighted probability for stage 3.
    /// Null unless the allocation is automatic; null on a stage 3 row not yet rescored (FR-021).
    /// </summary>
    public decimal? AutomaticConfidence { get; private set; }

    /// <summary>When the current allocation was made: the order learning signals are read in.</summary>
    public DateTimeOffset? AllocationDecidedAtUtc { get; private set; }

    /// <summary>Raised by every allocation change, so the engine never overwrites a newer one.</summary>
    public int AllocationVersion { get; private set; }

    public string? DescriptionKey { get; private set; }

    /// <summary>Null is no merchant.</summary>
    public string? MerchantKey { get; private set; }

    public int MerchantRulesVersion { get; private set; }

    /// <summary>
    /// Applies the user's allocation and says whether it changed: a different category, or an
    /// automatic one confirmed as the user's own. The caller checks ownership.
    /// </summary>
    public bool AllocateManually(Guid? categoryNodeId, DateTimeOffset now)
    {
        AllocationSource? source = categoryNodeId is null ? null : Transactions.AllocationSource.Manual;
        if (CategoryNodeId == categoryNodeId && AllocationSource == source)
        {
            return false;
        }

        Apply(categoryNodeId, source, null, null, now);
        return true;
    }

    /// <summary>
    /// Applies the engine's result and says whether anything changed; a null category returns the
    /// transaction to Unallocated. A manual allocation is never changed.
    /// </summary>
    public bool TryAllocateAutomatically(
        Guid? categoryNodeId,
        AutomaticStage stage,
        decimal confidence,
        DateTimeOffset now)
    {
        if (AllocationSource == Transactions.AllocationSource.Manual)
        {
            return false;
        }

        AllocationSource? source = categoryNodeId is null ? null : Transactions.AllocationSource.Automatic;
        AutomaticStage? applied = categoryNodeId is null ? null : stage;
        if (CategoryNodeId == categoryNodeId && AllocationSource == source && AutomaticStage == applied)
        {
            return false;
        }

        Apply(categoryNodeId, source, applied, categoryNodeId is null ? null : confidence, now);
        return true;
    }

    /// <summary>
    /// Stores a new confidence for the current automatic allocation without changing it (FR-023).
    /// The version rises so a stale write is refused; no decision time or audit entry changes.
    /// </summary>
    public bool TryUpdateAutomaticConfidence(decimal confidence)
    {
        if (AllocationSource != Transactions.AllocationSource.Automatic || AutomaticConfidence == confidence)
        {
            return false;
        }

        AutomaticConfidence = confidence;
        AllocationVersion++;
        return true;
    }

    /// <summary>The release backfill's decision time for an allocation made before times were kept.</summary>
    public void BackfillDecisionTime(DateTimeOffset decidedAtUtc) => AllocationDecidedAtUtc ??= decidedAtUtc;

    public void SetKeys(string descriptionKey, string? merchantKey, int rulesVersion)
    {
        DescriptionKey = descriptionKey;
        MerchantKey = merchantKey;
        MerchantRulesVersion = rulesVersion;
    }

    private void Apply(
        Guid? categoryNodeId,
        AllocationSource? source,
        AutomaticStage? stage,
        decimal? confidence,
        DateTimeOffset now)
    {
        CategoryNodeId = categoryNodeId;
        AllocationSource = source;
        AutomaticStage = stage;
        AutomaticConfidence = confidence;
        AllocationDecidedAtUtc = now;
        AllocationVersion++;
    }

    public static bool TryCreate(
        Guid accountId,
        DateOnly transactionDate,
        string? description,
        decimal amount,
        TransactionDirection direction,
        decimal? balance,
        int sequence,
        DateTimeOffset createdAtUtc,
        out Transaction? transaction)
    {
        if (accountId == Guid.Empty
            || !AccountDescriptionValidator.IsValid(description)
            || amount < 0
            || !AmountPrecision.IsValid(amount)
            || (balance is not null && !AmountPrecision.IsValid(balance.Value))
            || sequence < 1
            || !Enum.IsDefined(direction))
        {
            transaction = null;
            return false;
        }

        transaction = new Transaction(
            accountId,
            transactionDate,
            description!,
            amount,
            direction,
            balance,
            sequence,
            createdAtUtc);
        return true;
    }
}

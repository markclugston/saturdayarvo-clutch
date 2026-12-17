using Clutch.API.Domain.Transactions;

namespace Clutch.API.Domain.Categorisation;

public enum CategorisationWorkKind
{
    Keys,
    Account,
    All,
}

/// <summary>Pending work, kept until a completed run has covered it (FR-063). Not audit data.</summary>
public sealed class CategorisationWorkItem
{
    private CategorisationWorkItem()
    {
    }

    private CategorisationWorkItem(string ownerUserId, CategorisationWorkKind kind, DateTimeOffset createdAtUtc)
    {
        OwnerUserId = ownerUserId;
        Kind = kind;
        CreatedAtUtc = createdAtUtc;
    }

    public long Id { get; private set; }

    public string OwnerUserId { get; private set; } = string.Empty;

    public CategorisationWorkKind Kind { get; private set; }

    public TransactionDirection? Direction { get; private set; }

    public string? DescriptionKey { get; private set; }

    public string? MerchantKey { get; private set; }

    public Guid? AccountId { get; private set; }

    public DateOnly? ResumeAfterDate { get; private set; }

    public Guid? ResumeAfterId { get; private set; }

    public DateTimeOffset CreatedAtUtc { get; private set; }

    public int FailedAttempts { get; private set; }

    public DateTimeOffset? RetryNotBeforeUtc { get; private set; }

    public static CategorisationWorkItem ForKeys(
        string ownerUserId,
        TransactionDirection direction,
        string descriptionKey,
        string? merchantKey,
        DateTimeOffset now) =>
        new(ownerUserId, CategorisationWorkKind.Keys, now)
        {
            Direction = direction,
            DescriptionKey = descriptionKey,
            MerchantKey = merchantKey,
        };

    public static CategorisationWorkItem ForAccount(string ownerUserId, Guid accountId, DateTimeOffset now) =>
        new(ownerUserId, CategorisationWorkKind.Account, now) { AccountId = accountId };

    public static CategorisationWorkItem ForAll(string ownerUserId, DateTimeOffset now) =>
        new(ownerUserId, CategorisationWorkKind.All, now);
}

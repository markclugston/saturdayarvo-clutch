using Clutch.API.Domain.Transactions;

namespace Clutch.API.Domain.Budget;

/// <summary>Which transactions a note covers.</summary>
public enum TransactionNoteCoverage
{
    Description,
    Merchant,
    Transaction,
}

/// <summary>
/// The user's explanation of what a description means, shown on every transaction its coverage and
/// key match. The text is financial data: never log it (SEC-003).
/// </summary>
public sealed class TransactionNote
{
    private TransactionNote()
    {
    }

    /// <param name="text">Already validated and trimmed (<see cref="TransactionNoteValidator"/>).</param>
    public TransactionNote(
        string ownerUserId,
        TransactionNoteCoverage coverage,
        Transaction transaction,
        string text,
        DateTimeOffset createdAtUtc)
    {
        if (!CoveragesFor(transaction.DescriptionKey, transaction.MerchantKey).Contains(coverage))
        {
            throw new ArgumentException("The transaction does not offer this coverage.", nameof(coverage));
        }

        Id = Guid.NewGuid();
        OwnerUserId = ownerUserId;
        Coverage = coverage;
        Key = KeyFor(coverage, transaction.Id, transaction.DescriptionKey, transaction.MerchantKey)!;
        TransactionId = coverage == TransactionNoteCoverage.Transaction ? transaction.Id : null;
        Text = text;
        Version = 1;
        CreatedAtUtc = createdAtUtc;
        UpdatedAtUtc = createdAtUtc;
    }

    public Guid Id { get; private set; }

    public string OwnerUserId { get; private set; } = string.Empty;

    public TransactionNoteCoverage Coverage { get; private set; }

    public string Key { get; private set; } = string.Empty;

    /// <summary>Set only for <see cref="TransactionNoteCoverage.Transaction"/>.</summary>
    public Guid? TransactionId { get; private set; }

    public string Text { get; private set; } = string.Empty;

    public int Version { get; private set; }

    public DateTimeOffset CreatedAtUtc { get; private set; }

    public DateTimeOffset UpdatedAtUtc { get; private set; }

    /// <summary>
    /// The coverages a transaction with these keys may hold (FR-002, FR-002a, FR-003), the initial
    /// choice first. A transaction not yet keyed has none.
    /// </summary>
    public static IReadOnlyList<TransactionNoteCoverage> CoveragesFor(string? descriptionKey, string? merchantKey) =>
        descriptionKey switch
        {
            null => [],
            "" => [TransactionNoteCoverage.Transaction],
            _ when merchantKey is null => [TransactionNoteCoverage.Description],
            _ => [TransactionNoteCoverage.Description, TransactionNoteCoverage.Merchant],
        };

    /// <summary>The key a note of the coverage has for the transaction, or null when it offers none.</summary>
    public static string? KeyFor(
        TransactionNoteCoverage coverage,
        Guid transactionId,
        string? descriptionKey,
        string? merchantKey) =>
        CoveragesFor(descriptionKey, merchantKey).Contains(coverage)
            ? coverage switch
            {
                TransactionNoteCoverage.Description => descriptionKey,
                TransactionNoteCoverage.Merchant => merchantKey,
                _ => transactionId.ToString("D"),
            }
            : null;

    /// <summary>Replaces the text; the coverage never changes (FR-006).</summary>
    public void Change(string text, DateTimeOffset updatedAtUtc)
    {
        Text = text;
        Version++;
        UpdatedAtUtc = updatedAtUtc;
    }
}

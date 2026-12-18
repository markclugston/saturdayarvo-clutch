using System.Globalization;
using Clutch.API.Domain.Audit;
using Clutch.API.Domain.Categorisation;
using Clutch.API.Domain.Transactions;

namespace Clutch.API.Application.Categorisation;

/// <summary>The text of the allocation audit rows (contracts/audit.md). Rows are only ever added.</summary>
public static class CategorisationAuditWriter
{
    /// <summary>
    /// The start of a manual allocation's text. The release backfill matches it to find when an
    /// existing allocation was decided (research R1).
    /// </summary>
    public static string MovedFromPrefix(string description, DateOnly date, decimal amount) =>
        $"{Subject(description, date, amount)} was moved from ";

    public static Audit ManualAllocation(
        string ownerUserId,
        DateTimeOffset now,
        Transaction row,
        string oldPath,
        string newPath,
        AutomaticStage? corrected) =>
        new(
            ownerUserId,
            now,
            corrected is null ? "TransactionAllocate" : "TransactionAllocateCorrection",
            MovedFromPrefix(row.Description, row.TransactionDate, row.Amount)
            + $"{oldPath} to {newPath}"
            + (corrected is { } stage ? $", correcting {StageName(stage)}." : "."));

    /// <summary>The evidence of a step 1 allocation (contracts/audit.md).</summary>
    public static string ExactEvidence(CertaintyResult certainty) =>
        $"all {certainty.Signals} decisions for this description name this category{SetAside(certainty)}";

    /// <summary>The evidence of a step 2 allocation (contracts/audit.md).</summary>
    public static string MerchantEvidence(CertaintyResult certainty, string? merchant) =>
        $"all {certainty.Signals} decisions for merchant {merchant} name this category{SetAside(certainty)}";

    private static string SetAside(CertaintyResult certainty) =>
        certainty.SetAside > 0
            ? $"; {certainty.SetAside} older than {CategorisationSettings.ConflictAgeMonths} months set aside"
            : string.Empty;

    /// <param name="stage">"exact matching", "merchant matching", "ML model n" or "re-evaluation".</param>
    /// <param name="confidencePercent">Null for a return to Unallocated, which has none (FR-023).</param>
    /// <param name="duringRelearn">The change was made by a full relearn run (FR-050).</param>
    public static Audit Automatic(
        string ownerUserId,
        DateTimeOffset now,
        string description,
        DateOnly date,
        decimal amount,
        string oldPath,
        string newPath,
        string stage,
        string evidence,
        int? confidencePercent = null,
        bool duringRelearn = false) =>
        new(
            ownerUserId,
            now,
            "TransactionAutoCategorise",
            $"{Subject(description, date, amount)} was categorised automatically from {oldPath} to {newPath} "
            + $"by {stage}: {evidence}."
            + (confidencePercent is { } percent ? $" Confidence {percent}%." : string.Empty)
            + (duringRelearn ? " During a full relearn." : string.Empty));

    public static string StageName(AutomaticStage stage) =>
        stage switch
        {
            AutomaticStage.Exact => "exact matching",
            AutomaticStage.Merchant => "merchant matching",
            _ => "ML",
        };

    private static string Subject(string description, DateOnly date, decimal amount) =>
        $"Transaction {description} ({date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)}, "
        + $"{amount.ToString("0.############################", CultureInfo.InvariantCulture)})";
}

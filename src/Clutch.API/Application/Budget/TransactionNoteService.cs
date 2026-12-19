using Clutch.API.Api.ProblemDetails;
using Clutch.API.Domain.Budget;
using Clutch.API.Infrastructure.Persistence;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace Clutch.API.Application.Budget;

public sealed record TransactionNoteItem(Guid Id, string Coverage, string Text, int Version)
{
    public static TransactionNoteItem From(TransactionNote note) =>
        new(note.Id, note.Coverage.ToString(), note.Text, note.Version);
}

/// <summary>
/// Adds, edits and removes the user's transaction notes (077). Note text is financial data: it is
/// never logged, tagged on a metric or repeated in an error (SEC-003).
/// </summary>
public sealed class TransactionNoteService(
    AppDbContext dbContext,
    TimeProvider timeProvider,
    ILogger<TransactionNoteService> logger)
{
    public const string ChangedProblemType = "/problems/transaction-note-changed";

    private const string TransactionMessage = "Choose a transaction.";
    private const string CoverageMessage = "Choose what the note covers.";
    private const string VersionMessage = "Enter the note's version, 1 or more.";

    public async Task<TransactionNoteItem> AddAsync(
        string ownerUserId,
        Guid? transactionId,
        string? coverageText,
        string? text,
        CancellationToken cancellationToken)
    {
        var errors = new Dictionary<string, string[]>();
        if (transactionId is null)
        {
            errors["transactionId"] = [TransactionMessage];
        }

        // Names only: parsing the enum would also take a number.
        TransactionNoteCoverage? coverage = coverageText switch
        {
            nameof(TransactionNoteCoverage.Description) => TransactionNoteCoverage.Description,
            nameof(TransactionNoteCoverage.Merchant) => TransactionNoteCoverage.Merchant,
            nameof(TransactionNoteCoverage.Transaction) => TransactionNoteCoverage.Transaction,
            _ => null,
        };
        if (coverage is null)
        {
            errors["coverage"] = [CoverageMessage];
        }

        var validated = TransactionNoteValidator.Validate(text);
        if (validated.Error is { } textError)
        {
            errors["text"] = [textError];
        }

        if (errors.Count > 0)
        {
            throw Invalid(errors);
        }

        var transaction = await (
            from item in dbContext.Transactions.AsNoTracking()
            join account in dbContext.Accounts on item.AccountId equals account.Id
            where item.Id == transactionId && account.OwnerUserId == ownerUserId
            select item)
            .SingleOrDefaultAsync(cancellationToken)
            ?? throw new ApiProblemException(
                StatusCodes.Status404NotFound,
                "Transaction not found.",
                "The transaction does not exist or is not available to this user.");
        if (!TransactionNote.CoveragesFor(transaction.DescriptionKey, transaction.MerchantKey).Contains(coverage!.Value))
        {
            throw Invalid(new Dictionary<string, string[]> { ["coverage"] = [CoverageMessage] });
        }

        var note = new TransactionNote(
            ownerUserId, coverage.Value, transaction, validated.Text, timeProvider.GetUtcNow());
        dbContext.TransactionNotes.Add(note);
        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception)
            when (exception.InnerException is SqlException { Number: 2601 or 2627 })
        {
            throw Changed();
        }

        Saved(note.Id, "added");
        return TransactionNoteItem.From(note);
    }

    /// <summary>Saves the text, or removes the note when it is blank and returns null (FR-007).</summary>
    public async Task<TransactionNoteItem?> SaveAsync(
        string ownerUserId,
        Guid noteId,
        string? text,
        int? version,
        CancellationToken cancellationToken)
    {
        var validated = TransactionNoteValidator.Validate(text);
        var remove = text is not null && validated.Text.Length == 0;
        var errors = new Dictionary<string, string[]>();
        if (!remove && validated.Error is { } textError)
        {
            errors["text"] = [textError];
        }

        if (version is not >= 1)
        {
            errors["version"] = [VersionMessage];
        }

        if (errors.Count > 0)
        {
            throw Invalid(errors);
        }

        // Another user's note reads as removed, which reveals nothing about it.
        var note = await dbContext.TransactionNotes
            .SingleOrDefaultAsync(item => item.Id == noteId && item.OwnerUserId == ownerUserId, cancellationToken);
        if (note is null || note.Version != version)
        {
            throw Changed();
        }

        if (remove)
        {
            dbContext.TransactionNotes.Remove(note);
        }
        else
        {
            note.Change(validated.Text, timeProvider.GetUtcNow());
        }

        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            throw Changed();
        }

        Saved(note.Id, remove ? "removed" : "edited");
        return remove ? null : TransactionNoteItem.From(note);
    }

    private void Saved(Guid noteId, string outcome)
    {
        BudgetReviewMetrics.RecordNote(outcome);
        logger.LogInformation("Transaction note {NoteId} was {Outcome}.", noteId, outcome);
    }

    private static ApiProblemException Changed()
    {
        BudgetReviewMetrics.RecordNote("conflict");
        return new ApiProblemException(
            StatusCodes.Status409Conflict,
            "This note was changed elsewhere",
            "Reload to see the latest note, then try again.",
            type: ChangedProblemType);
    }

    private static ApiProblemException Invalid(IReadOnlyDictionary<string, string[]> errors) =>
        new(
            StatusCodes.Status400BadRequest,
            "The note is invalid.",
            "Correct the named values and try again.",
            errors);
}

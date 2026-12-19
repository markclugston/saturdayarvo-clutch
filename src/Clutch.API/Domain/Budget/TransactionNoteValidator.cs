namespace Clutch.API.Domain.Budget;

/// <summary>The trimmed note text, and why it cannot be stored.</summary>
public sealed record TransactionNoteTextResult(string Text, string? Error);

/// <summary>The note text rule; <c>transactionNoteValidation.ts</c> holds the browser copy.</summary>
public static class TransactionNoteValidator
{
    public const int MaximumLength = 500;
    public const string RequiredMessage = "Enter a note.";
    public const string TooLongMessage = "Enter a note of up to 500 characters.";

    public static TransactionNoteTextResult Validate(string? text)
    {
        var trimmed = text?.Trim() ?? string.Empty;
        var error = trimmed.Length == 0
            ? RequiredMessage
            : trimmed.Length > MaximumLength ? TooLongMessage : null;
        return new TransactionNoteTextResult(trimmed, error);
    }
}

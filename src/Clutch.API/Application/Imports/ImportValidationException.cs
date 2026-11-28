namespace Clutch.API.Application.Imports;

public sealed class ImportValidationException(
    string code,
    string message,
    int? rowNumber = null,
    string? field = null,
    IReadOnlyDictionary<string, string[]>? fieldErrors = null) : Exception(message)
{
    public string Code { get; } = code;

    public int? RowNumber { get; } = rowNumber;

    public string? Field { get; } = field;

    /// <summary>Failing mapping fields, keyed by JSON property name.</summary>
    public IReadOnlyDictionary<string, string[]> FieldErrors { get; } =
        fieldErrors ?? new Dictionary<string, string[]>();
}

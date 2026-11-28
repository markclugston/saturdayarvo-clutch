using Clutch.API.Domain.Accounts;

namespace Clutch.API.Domain.Imports;

public static class ImportSettingName
{
    public const int MaximumLength = 100;
    public const string RequiredMessage = "Enter a setting name.";
    public const string TooLongMessage = "Use 100 characters or fewer.";
    public const string IdentifierMessage = "Do not include account or card numbers.";
    public const string DuplicateMessage =
        "A setting with this name already exists. Enter a different name.";

    /// <summary>Returns why the trimmed name is unusable, or null. Uniqueness is checked against storage.</summary>
    public static string? Validate(string? name)
    {
        var trimmed = name?.Trim();
        if (string.IsNullOrEmpty(trimmed))
        {
            return RequiredMessage;
        }

        if (trimmed.Length > MaximumLength)
        {
            return TooLongMessage;
        }

        return AccountDescriptionValidator.ContainsFinancialIdentifier(trimmed)
            ? IdentifierMessage
            : null;
    }
}

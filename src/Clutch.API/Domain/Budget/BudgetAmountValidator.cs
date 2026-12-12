using System.Globalization;
using System.Text.RegularExpressions;

namespace Clutch.API.Domain.Budget;

public sealed record BudgetAmountResult(decimal? Amount, string? Error);

/// <summary>The budget amount rules; <c>budgetValidation.ts</c> holds the browser copy.</summary>
public static class BudgetAmountValidator
{
    public const decimal MaximumAmount = 999_999_999_999.99m;
    public const string RequiredMessage = "Enter a budget amount.";
    public const string NegativeMessage = "Enter a budget of 0 or more.";
    public const string DecimalPlacesMessage = "Enter a budget with at most 2 decimal places.";
    public const string MaximumMessage = "Enter a budget up to 999,999,999,999.99.";

    private static readonly Regex Shape = new(
        @"^[+-]?([0-9]+(\.[0-9]*)?|\.[0-9]+)\z",
        RegexOptions.CultureInvariant,
        TimeSpan.FromSeconds(1));

    // The rules are judged on the text, as the browser does: decimal parsing rounds away digits
    // it cannot hold, which would accept what the browser refuses.
    public static BudgetAmountResult Validate(string? text)
    {
        var trimmed = text?.Trim() ?? string.Empty;
        if (!Shape.IsMatch(trimmed))
        {
            return new BudgetAmountResult(null, RequiredMessage);
        }

        if (trimmed.StartsWith('-') && trimmed.AsSpan().IndexOfAnyInRange('1', '9') >= 0)
        {
            return new BudgetAmountResult(null, NegativeMessage);
        }

        var point = trimmed.IndexOf('.', StringComparison.Ordinal);
        if (point >= 0 && trimmed[(point + 1)..].TrimEnd('0').Length > 2)
        {
            return new BudgetAmountResult(null, DecimalPlacesMessage);
        }

        // A value too large for decimal is over the maximum.
        return decimal.TryParse(
                trimmed,
                NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint,
                CultureInfo.InvariantCulture,
                out var amount)
            && amount <= MaximumAmount
                ? new BudgetAmountResult(amount, null)
                : new BudgetAmountResult(null, MaximumMessage);
    }

    public static BudgetAmountResult Validate(decimal? amount) =>
        amount is { } value
            ? Validate(value.ToString(CultureInfo.InvariantCulture))
            : new BudgetAmountResult(null, RequiredMessage);
}

using System.Globalization;
using Clutch.API.Domain.Shared;

namespace Clutch.API.Domain.Accounts;

public sealed record AvailableBalanceCandidate(string? BalanceDate, decimal? Amount);

public sealed record ValidAvailableBalance(DateOnly BalanceDate, decimal Amount);

// One message per field key, as the available balances contract's validation table lists them.
// BalanceDate is set whenever the date itself is acceptable, so the duplicate check can still run
// when only the amount fails.
public sealed record AvailableBalanceValidationResult(
    IReadOnlyDictionary<string, string> Errors,
    DateOnly? BalanceDate,
    ValidAvailableBalance? Value);

public static class AvailableBalanceValidator
{
    // Either side of zero: an account may be overdrawn. The column is decimal(18,2).
    public const decimal MaximumAmount = 999_999_999_999.99m;

    // Checked against stored entries, so the service reports it.
    public const string DuplicateDateMessage = "An available balance already exists for this date";

    private const string DateFormat = "yyyy-MM-dd";

    public static AvailableBalanceValidationResult Validate(
        AvailableBalanceCandidate candidate,
        Currency currency,
        TimeProvider timeProvider)
    {
        var errors = new Dictionary<string, string>(StringComparer.Ordinal);
        var date = ValidateDate(candidate.BalanceDate, timeProvider, errors);
        var amount = ValidateAmount(candidate.Amount, currency, errors);

        var value = date is { } validDate && amount is { } validAmount
            ? new ValidAvailableBalance(validDate, validAmount)
            : null;
        return new AvailableBalanceValidationResult(errors, date, value);
    }

    private static DateOnly? ValidateDate(
        string? value,
        TimeProvider timeProvider,
        Dictionary<string, string> errors)
    {
        if (!DateOnly.TryParseExact(
            value,
            DateFormat,
            CultureInfo.InvariantCulture,
            DateTimeStyles.None,
            out var date))
        {
            errors["balanceDate"] = "Enter a valid date";
            return null;
        }

        // The latest date anywhere in the world (UTC+14), so a valid local date is never rejected.
        var latest = DateOnly.FromDateTime(timeProvider.GetUtcNow().AddHours(14).UtcDateTime);
        if (date > latest)
        {
            errors["balanceDate"] = "Enter a date that is not in the future";
            return null;
        }

        return date;
    }

    private static decimal? ValidateAmount(
        decimal? value,
        Currency currency,
        Dictionary<string, string> errors)
    {
        if (value is not { } amount)
        {
            errors["amount"] = "Enter an amount";
            return null;
        }

        if (amount is < -MaximumAmount or > MaximumAmount)
        {
            errors["amount"] = "Enter an amount between -999,999,999,999.99 and 999,999,999,999.99";
            return null;
        }

        if (amount != decimal.Round(amount, currency.MinorUnits))
        {
            errors["amount"] = currency.MinorUnits == 0
                ? $"{currency.Code} values have no decimal places"
                : $"Enter at most {currency.MinorUnits} decimal places";
            return null;
        }

        return amount;
    }
}

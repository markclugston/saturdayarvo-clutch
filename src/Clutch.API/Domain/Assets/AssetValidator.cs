using System.Globalization;
using Clutch.API.Domain.Accounts;
using Clutch.API.Domain.Shared;

namespace Clutch.API.Domain.Assets;

public sealed record ValuationCandidate(string? Id, decimal? Value, string? ValuationDate);

public sealed record CashFlowRulesCandidate(
    string? IncomeAccountId,
    string? ExpenseAccountId,
    IReadOnlyList<string?> IncomeDescriptions);

// The cash flow rules are null on create, which does not read them.
public sealed record AssetCandidate(
    string? Name,
    string? Description,
    string? CurrencyCode,
    IReadOnlyList<ValuationCandidate> Valuations,
    CashFlowRulesCandidate? CashFlowRules = null);

public sealed record ValidValuation(Guid? Id, decimal Value, DateOnly ValuationDate);

public sealed record ValidCashFlowRules(
    Guid? IncomeAccountId,
    Guid? ExpenseAccountId,
    IReadOnlyList<string> IncomeDescriptions);

public sealed record ValidAsset(
    string Name,
    string? Description,
    Currency Currency,
    IReadOnlyList<ValidValuation> Valuations,
    ValidCashFlowRules? CashFlowRules = null);

// One message per field key, as the assets API contract's validation table lists them.
public sealed record AssetValidationResult(
    IReadOnlyDictionary<string, string> Errors,
    ValidAsset? Value);

public static class AssetValidator
{
    public const decimal MaximumValue = 999_999_999_999.99m;
    public const string UnknownValuationMessage = "This valuation is no longer part of the asset";
    public const string ReservedNameMessage = "This name is reserved for the system Savings asset";

    // Checked by AssetService, which can see the owner's other assets.
    public const string DuplicateNameMessage = "An asset with this name already exists";
    private const string DateFormat = "yyyy-MM-dd";

    public const string AccountMessage = "Choose one of your accounts";

    // The most decimal places any value may have; the column is decimal(18,2).
    private const int MaximumMinorUnits = 2;

    public static AssetValidationResult Validate(AssetCandidate candidate, TimeProvider timeProvider)
    {
        var errors = new Dictionary<string, string>(StringComparer.Ordinal);
        var name = ValidateName(candidate.Name, errors);
        var description = ValidateDescription(candidate.Description, errors);
        if (!Currency.TryGet(candidate.CurrencyCode, out var currency))
        {
            errors["currencyCode"] = "Select a currency";
        }

        var valuations = ValidateValuations(candidate.Valuations, currency, timeProvider, errors);

        var rules = candidate.CashFlowRules is { } rulesCandidate
            ? ValidateCashFlowRules(rulesCandidate, errors)
            : null;

        return errors.Count > 0
            ? new AssetValidationResult(errors, null)
            : new AssetValidationResult(errors, new ValidAsset(name!, description, currency!, valuations, rules));
    }

    private static string? ValidateName(string? value, Dictionary<string, string> errors)
    {
        var trimmed = value?.Trim();
        if (string.IsNullOrEmpty(trimmed))
        {
            errors["name"] = "Enter a name";
            return null;
        }

        if (trimmed.Length > Asset.MaximumNameLength)
        {
            errors["name"] = "Enter a name of up to 100 characters";
            return null;
        }

        if (NameKey.For(trimmed) == NameKey.For(Savings.Name))
        {
            errors["name"] = ReservedNameMessage;
            return null;
        }

        return trimmed;
    }

    private static string? ValidateDescription(string? value, Dictionary<string, string> errors)
    {
        var trimmed = value?.Trim();
        if (string.IsNullOrEmpty(trimmed))
        {
            return null;
        }

        if (trimmed.Length > Asset.MaximumDescriptionLength)
        {
            errors["description"] = "Enter a description of up to 500 characters";
            return null;
        }

        return trimmed;
    }

    // Whether the caller owns each account is checked by AssetService.
    private static ValidCashFlowRules ValidateCashFlowRules(
        CashFlowRulesCandidate candidate,
        Dictionary<string, string> errors) =>
        new(
            ValidateAccountId(candidate.IncomeAccountId, "incomeAccountId", errors),
            ValidateAccountId(candidate.ExpenseAccountId, "expenseAccountId", errors),
            ValidateIncomeDescriptions(candidate.IncomeDescriptions, errors));

    private static Guid? ValidateAccountId(string? value, string key, Dictionary<string, string> errors)
    {
        if (string.IsNullOrEmpty(value))
        {
            return null;
        }

        if (Guid.TryParse(value, out var id) && id != Guid.Empty)
        {
            return id;
        }

        errors[key] = AccountMessage;
        return null;
    }

    private static List<string> ValidateIncomeDescriptions(
        IReadOnlyList<string?> values,
        Dictionary<string, string> errors)
    {
        var valid = new List<string>();
        // Refused whole, without checking each of an unbounded number of entries.
        if (values.Count > Asset.MaximumIncomeDescriptions)
        {
            errors["incomeDescriptions"] = "Add up to 20 descriptions";
            return valid;
        }

        var keys = new HashSet<string>(StringComparer.Ordinal);
        for (var index = 0; index < values.Count; index++)
        {
            var key = $"incomeDescriptions[{index}]";
            var trimmed = values[index]?.Trim();
            if (string.IsNullOrEmpty(trimmed))
            {
                errors[key] = "Enter a description";
            }
            else if (trimmed.Length > AssetIncomeDescription.MaximumLength)
            {
                errors[key] = "Enter a description of up to 100 characters";
            }
            else if (AccountDescriptionValidator.ContainsFinancialIdentifier(trimmed))
            {
                errors[key] = "Remove account and card numbers from the description";
            }
            else if (!keys.Add(NameKey.For(trimmed)))
            {
                errors[key] = "This description is already in the list";
            }
            else
            {
                valid.Add(trimmed);
            }
        }

        return valid;
    }

    private static List<ValidValuation> ValidateValuations(
        IReadOnlyList<ValuationCandidate> candidates,
        Currency? currency,
        TimeProvider timeProvider,
        Dictionary<string, string> errors)
    {
        var valid = new List<ValidValuation>();
        if (candidates.Count == 0)
        {
            errors["valuations"] = "Add at least one valuation";
            return valid;
        }

        var dates = candidates.Select(candidate => ParseDate(candidate.ValuationDate)).ToList();
        var datesUsedTwice = dates
            .Where(date => date is not null)
            .GroupBy(date => date!.Value)
            .Where(group => group.Count() > 1)
            .Select(group => group.Key)
            .ToHashSet();
        // The latest date anywhere in the world (UTC+14), so a valid local date is never rejected.
        var latest = DateOnly.FromDateTime(timeProvider.GetUtcNow().AddHours(14).UtcDateTime);

        for (var index = 0; index < candidates.Count; index++)
        {
            var candidate = candidates[index];
            var prefix = $"valuations[{index}]";

            Guid? id = null;
            if (candidate.Id is not null)
            {
                if (Guid.TryParse(candidate.Id, out var parsed) && parsed != Guid.Empty)
                {
                    id = parsed;
                }
                else
                {
                    errors[$"{prefix}.id"] = UnknownValuationMessage;
                }
            }

            var value = ValidateValue(candidate.Value, currency, $"{prefix}.value", errors);

            var date = dates[index];
            var dateKey = $"{prefix}.valuationDate";
            if (date is null)
            {
                errors[dateKey] = "Enter a valid date";
            }
            else if (date.Value > latest)
            {
                errors[dateKey] = "Enter a date that is not in the future";
            }
            else if (datesUsedTwice.Contains(date.Value))
            {
                errors[dateKey] = "This valuation date is already used";
            }

            if (value is not null && date is not null)
            {
                valid.Add(new ValidValuation(id, value.Value, date.Value));
            }
        }

        return valid;
    }

    private static decimal? ValidateValue(
        decimal? value,
        Currency? currency,
        string key,
        Dictionary<string, string> errors)
    {
        if (value is null)
        {
            errors[key] = "Enter a value";
            return null;
        }

        if (value < 0)
        {
            errors[key] = "Enter a value of 0 or more";
            return null;
        }

        if (value > MaximumValue)
        {
            errors[key] = "Enter a value up to 999,999,999,999.99";
            return null;
        }

        var minorUnits = currency?.MinorUnits ?? MaximumMinorUnits;
        if (value != decimal.Round(value.Value, minorUnits))
        {
            errors[key] = minorUnits == 0
                ? $"{currency!.Code} values have no decimal places"
                : $"Enter at most {minorUnits} decimal places";
            return null;
        }

        return value;
    }

    private static DateOnly? ParseDate(string? value) =>
        value is not null
        && DateOnly.TryParseExact(
            value,
            DateFormat,
            CultureInfo.InvariantCulture,
            DateTimeStyles.None,
            out var date)
            ? date
            : null;
}

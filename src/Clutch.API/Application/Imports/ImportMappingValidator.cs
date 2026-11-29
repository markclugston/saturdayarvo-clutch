using System.Text.Json;
using Clutch.API.Domain.Accounts;
using Clutch.API.Domain.Imports;
using Clutch.API.Domain.Shared;

namespace Clutch.API.Application.Imports;

/// <summary>Validates a column mapping, reporting every failing field by its JSON property name.</summary>
public static class ImportMappingValidator
{
    private const int MaximumDirectionValueLength = 100;

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private static readonly HashSet<string> SupportedDateFormats = new(StringComparer.Ordinal)
    {
        "yyyy-MM-dd",
        "yyyyMMdd",
        "dd/MM/yyyy",
        "d/M/yyyy",
        "MM/dd/yyyy",
        "M/d/yyyy",
        "dd-MM-yyyy",
        "MM-dd-yyyy",
        "dd.MM.yyyy",
    };

    private static readonly (string Name, Type Type, string? RequiredMessage)[] Properties =
    [
        ("dateColumn", typeof(int), "Select the transaction date column."),
        ("descriptionColumn", typeof(int), "Select the description column."),
        ("dateFormat", typeof(string), "Select a date format."),
        ("amountMode", typeof(ImportAmountMode), "Select an amount mapping."),
        ("signedAmountColumn", typeof(int), null),
        ("incomingAmountColumn", typeof(int), null),
        ("outgoingAmountColumn", typeof(int), null),
        ("amountColumn", typeof(int), null),
        ("directionColumn", typeof(int), null),
        ("incomingSign", typeof(IncomingSign), null),
        ("incomingDirectionValue", typeof(string), null),
        ("outgoingDirectionValue", typeof(string), null),
        ("numberFormat", typeof(string), "Select the number format used in this file."),
        ("balanceColumn", typeof(int), null),
    ];

    /// <summary>
    /// Reads new or stored mapping JSON. Absent required values are reported rather than
    /// defaulted, which would silently read a missing column as the first one.
    /// </summary>
    public static ImportMappingParseResult Parse(string? json, string? currencyCode = null)
    {
        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(json ?? string.Empty);
        }
        catch (JsonException)
        {
            return Unreadable();
        }

        using (document)
        {
            if (document.RootElement.ValueKind != JsonValueKind.Object
                || ReadProperties(document.RootElement) is not { } properties)
            {
                return Unreadable();
            }

            var errors = new Dictionary<string, string>(StringComparer.Ordinal);
            var values = new Dictionary<string, object?>(StringComparer.Ordinal);
            foreach (var (name, type, requiredMessage) in Properties)
            {
                object? value = null;
                if (properties.TryGetValue(name, out var present) && present.ValueKind != JsonValueKind.Null)
                {
                    try
                    {
                        value = present.Deserialize(type, JsonOptions);
                    }
                    catch (JsonException)
                    {
                        errors[name] = "Enter a valid value.";
                        continue;
                    }
                }

                if (requiredMessage is not null
                    && (value is null || value is string text && string.IsNullOrWhiteSpace(text)))
                {
                    errors[name] = requiredMessage;
                }

                values[name] = value;
            }

            var mapping = new ImportMapping(
                Value<int>("dateColumn") ?? -1,
                Value<int>("descriptionColumn") ?? -1,
                values.GetValueOrDefault("dateFormat") as string ?? string.Empty,
                Value<ImportAmountMode>("amountMode") ?? (ImportAmountMode)(-1),
                Value<int>("signedAmountColumn"),
                Value<int>("incomingAmountColumn"),
                Value<int>("outgoingAmountColumn"),
                Value<int>("amountColumn"),
                Value<int>("directionColumn"),
                Value<IncomingSign>("incomingSign"),
                values.GetValueOrDefault("incomingDirectionValue") as string,
                values.GetValueOrDefault("outgoingDirectionValue") as string,
                values.GetValueOrDefault("numberFormat") as string,
                Value<int>("balanceColumn"));
            foreach (var (field, messages) in FindErrors(mapping, int.MaxValue))
            {
                // A value that could not be read already has its own, more precise, message.
                errors.TryAdd(field, messages[0]);
            }

            if (currencyCode is not null
                && !string.IsNullOrWhiteSpace(mapping.NumberFormat)
                && !CurrencyAmountFormatRegistry.TryGetFormat(currencyCode, mapping.NumberFormat, out _))
            {
                errors.TryAdd("numberFormat", "Select a number format supported by the account currency.");
            }

            return errors.Count == 0
                ? new ImportMappingParseResult(mapping, Empty)
                : new ImportMappingParseResult(null, ToErrorMap(errors));

            T? Value<T>(string name)
                where T : struct =>
                values.GetValueOrDefault(name) is T value ? value : null;
        }
    }

    // Names match ignoring case, the last one winning. Null when a name cannot be decoded as text.
    private static Dictionary<string, JsonElement>? ReadProperties(JsonElement root)
    {
        var properties = new Dictionary<string, JsonElement>(StringComparer.OrdinalIgnoreCase);
        try
        {
            foreach (var property in root.EnumerateObject())
            {
                properties[property.Name] = property.Value;
            }
        }
        catch (InvalidOperationException)
        {
            return null;
        }

        return properties;
    }

    public static IReadOnlyDictionary<string, string[]> FindErrors(ImportMapping mapping, int columnCount) =>
        ToErrorMap(Check(mapping, columnCount).Errors);

    public static void Validate(ImportMapping mapping, int columnCount)
    {
        var (errors, category) = Check(mapping, columnCount);
        if (errors.Count > 0)
        {
            throw new ImportValidationException(
                "InvalidMapping",
                "The column mapping is invalid.",
                field: category,
                fieldErrors: ToErrorMap(errors));
        }
    }

    // The category is the first failing group, which callers already report as "field".
    private static (Dictionary<string, string> Errors, string? Category) Check(
        ImportMapping mapping,
        int columnCount)
    {
        var errors = new Dictionary<string, string>(StringComparer.Ordinal);
        string? category = null;

        void Fail(string group, string field, string message)
        {
            category ??= group;
            errors.TryAdd(field, message);
        }

        if (!SupportedDateFormats.Contains(mapping.DateFormat ?? string.Empty))
        {
            Fail("DateFormat", "dateFormat", "Select a supported date format.");
        }

        var columns = new List<(string Field, int Column)>
        {
            ("dateColumn", mapping.DateColumn),
            ("descriptionColumn", mapping.DescriptionColumn),
        };

        void Column(string field, int? column)
        {
            if (column is null)
            {
                Fail("AmountMode", field, "Select a column.");
                return;
            }

            columns.Add((field, column.Value));
        }

        void Unused(params (string Field, bool Present)[] fields)
        {
            foreach (var (field, present) in fields)
            {
                if (present)
                {
                    Fail("AmountMode", field, "This value is not used by the selected amount mapping.");
                }
            }
        }

        void DirectionValue(string field, string? value)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                Fail("AmountMode", field, "Enter a direction value.");
            }
            else if (value.Length > MaximumDirectionValueLength)
            {
                Fail("AmountMode", field, "Use 100 characters or fewer.");
            }
            else if (AccountDescriptionValidator.ContainsFinancialIdentifier(value))
            {
                Fail("AmountMode", field, CsvFileConfigurationName.IdentifierMessage);
            }
        }

        switch (mapping.AmountMode)
        {
            case ImportAmountMode.Signed:
                Column("signedAmountColumn", mapping.SignedAmountColumn);
                if (mapping.IncomingSign is not { } sign || !Enum.IsDefined(sign))
                {
                    Fail("AmountMode", "incomingSign", "Select which amounts are incoming.");
                }

                Unused(
                    ("incomingAmountColumn", mapping.IncomingAmountColumn is not null),
                    ("outgoingAmountColumn", mapping.OutgoingAmountColumn is not null),
                    ("amountColumn", mapping.AmountColumn is not null),
                    ("directionColumn", mapping.DirectionColumn is not null),
                    ("incomingDirectionValue", mapping.IncomingDirectionValue is not null),
                    ("outgoingDirectionValue", mapping.OutgoingDirectionValue is not null));
                break;
            case ImportAmountMode.SeparateIncomingOutgoing:
                Column("incomingAmountColumn", mapping.IncomingAmountColumn);
                Column("outgoingAmountColumn", mapping.OutgoingAmountColumn);
                Unused(
                    ("signedAmountColumn", mapping.SignedAmountColumn is not null),
                    ("amountColumn", mapping.AmountColumn is not null),
                    ("directionColumn", mapping.DirectionColumn is not null),
                    ("incomingSign", mapping.IncomingSign is not null),
                    ("incomingDirectionValue", mapping.IncomingDirectionValue is not null),
                    ("outgoingDirectionValue", mapping.OutgoingDirectionValue is not null));
                break;
            case ImportAmountMode.AmountWithDirection:
                Column("amountColumn", mapping.AmountColumn);
                Column("directionColumn", mapping.DirectionColumn);
                DirectionValue("incomingDirectionValue", mapping.IncomingDirectionValue);
                DirectionValue("outgoingDirectionValue", mapping.OutgoingDirectionValue);
                if (mapping.IncomingDirectionValue is not null
                    && string.Equals(
                        mapping.IncomingDirectionValue,
                        mapping.OutgoingDirectionValue,
                        StringComparison.Ordinal))
                {
                    Fail(
                        "AmountMode",
                        "outgoingDirectionValue",
                        "Use different values for incoming and outgoing.");
                }

                Unused(
                    ("signedAmountColumn", mapping.SignedAmountColumn is not null),
                    ("incomingAmountColumn", mapping.IncomingAmountColumn is not null),
                    ("outgoingAmountColumn", mapping.OutgoingAmountColumn is not null),
                    ("incomingSign", mapping.IncomingSign is not null));
                break;
            default:
                Fail("AmountMode", "amountMode", "Select an amount mapping.");
                break;
        }

        if (mapping.BalanceColumn is not null)
        {
            columns.Add(("balanceColumn", mapping.BalanceColumn.Value));
        }

        var used = new HashSet<int>();
        foreach (var (field, column) in columns)
        {
            if (column < 0 || column >= columnCount)
            {
                Fail("Columns", field, "Select a column that is in the file.");
            }
            else if (!used.Add(column))
            {
                Fail("Columns", field, "Each column can be used only once.");
            }
        }

        return (errors, category);
    }

    private static readonly IReadOnlyDictionary<string, string[]> Empty =
        new Dictionary<string, string[]>();

    private static ImportMappingParseResult Unreadable() =>
        new(null, new Dictionary<string, string[]> { ["mapping"] = ["The column mapping could not be read."] });

    private static IReadOnlyDictionary<string, string[]> ToErrorMap(Dictionary<string, string> errors) =>
        errors.ToDictionary(pair => pair.Key, pair => new[] { pair.Value }, StringComparer.Ordinal);
}

public sealed record ImportMappingParseResult(
    ImportMapping? Mapping,
    IReadOnlyDictionary<string, string[]> Errors);

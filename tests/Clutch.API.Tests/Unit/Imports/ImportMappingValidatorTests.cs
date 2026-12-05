using Clutch.API.Application.Imports;

namespace Clutch.API.Tests.Unit.Imports;

public sealed class ImportMappingValidatorTests
{
    [Theory]
    [InlineData("{}")]
    [InlineData("""{"dateColumn":null,"descriptionColumn":null,"dateFormat":null,"amountMode":null}""")]
    public void Every_missing_required_value_is_reported(string json)
    {
        var result = ImportMappingValidator.Parse(json);

        Assert.Null(result.Mapping);
        Assert.Superset(
            new HashSet<string>
            {
                "dateColumn", "descriptionColumn", "dateFormat", "amountMode",
            },
            result.Errors.Keys.ToHashSet());
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("{")]
    [InlineData("null")]
    [InlineData("[]")]
    public void Unreadable_json_is_reported_against_the_mapping(string? json)
    {
        var result = ImportMappingValidator.Parse(json);

        Assert.Null(result.Mapping);
        Assert.Equal(["mapping"], result.Errors.Keys);
    }

    // Valid JSON whose escapes cannot be read as text must be rejected, not fail the request.
    [Theory]
    [InlineData("{\"\\uD800\":1}")]
    [InlineData("{\"dateFormat\":\"\\uD800\"}")]
    [InlineData("{\"amountMode\":\"\\uDC00\"}")]
    [InlineData("{\"incomingDirectionValue\":\"\\uD800\"}")]
    public void Text_that_cannot_be_decoded_is_reported_instead_of_throwing(string json)
    {
        var result = ImportMappingValidator.Parse(json);

        Assert.Null(result.Mapping);
        Assert.NotEmpty(result.Errors);
    }

    [Fact]
    public void Values_of_the_wrong_type_are_reported_by_field_with_other_failures()
    {
        const string json = """{"dateColumn":"first","descriptionColumn":1,"dateFormat":"nope","amountMode":"Sideways","signedAmountColumn":2}""";

        var result = ImportMappingValidator.Parse(json);

        Assert.Null(result.Mapping);
        Assert.Contains("dateColumn", result.Errors.Keys);
        Assert.Contains("amountMode", result.Errors.Keys);
        Assert.Contains("dateFormat", result.Errors.Keys);
        Assert.DoesNotContain("descriptionColumn", result.Errors.Keys);
    }

    [Fact]
    public void A_valid_mapping_is_returned_without_errors()
    {
        const string json = """{"DateColumn":0,"descriptionColumn":1,"dateFormat":"yyyy-MM-dd","amountMode":"Signed","signedAmountColumn":2,"incomingSign":"Positive"}""";

        var result = ImportMappingValidator.Parse(json);

        Assert.Empty(result.Errors);
        Assert.Equal(Signed(), result.Mapping);
    }

    [Fact]
    public void Every_supported_date_format_is_accepted() =>
        Assert.All(ImportDateFormat.All.Concat(["d/M/yyyy", "M/d/yyyy"]), format =>
            Assert.Empty(ImportMappingValidator.FindErrors(Signed() with { DateFormat = format }, 3)));

    [Fact]
    public void An_incoming_number_format_is_ignored()
    {
        var result = ImportMappingValidator.Parse("""{"dateColumn":0,"descriptionColumn":1,"dateFormat":"dd-MMM-yy","amountMode":"Signed","signedAmountColumn":2,"incomingSign":"Positive","numberFormat":7}""");

        Assert.Empty(result.Errors);
        Assert.Equal(Signed() with { DateFormat = "dd-MMM-yy" }, result.Mapping);
    }

    [Fact]
    public void All_failing_fields_are_reported_together()
    {
        var errors = ImportMappingValidator.FindErrors(
            Signed() with
            {
                DateFormat = "yy",
                DescriptionColumn = 0,
                IncomingSign = null,
                BalanceColumn = 9,
            },
            4);

        Assert.Equal(
            new[] { "balanceColumn", "dateFormat", "descriptionColumn", "incomingSign" },
            errors.Keys.Order(StringComparer.Ordinal));
        Assert.All(errors.Values, messages => Assert.NotEmpty(messages));
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(3)]
    public void A_column_outside_the_header_is_reported(int column)
    {
        var errors = ImportMappingValidator.FindErrors(Signed() with { SignedAmountColumn = column }, 3);

        Assert.Equal(["signedAmountColumn"], errors.Keys);
    }

    [Fact]
    public void A_balance_column_that_duplicates_another_column_is_reported()
    {
        var errors = ImportMappingValidator.FindErrors(Signed() with { BalanceColumn = 2 }, 5);

        Assert.Equal(["balanceColumn"], errors.Keys);
    }

    [Fact]
    public void Values_belonging_to_another_amount_mode_are_reported()
    {
        var errors = ImportMappingValidator.FindErrors(
            Signed() with { IncomingAmountColumn = 3, OutgoingDirectionValue = "DR" },
            5);

        Assert.Equal(
            new[] { "incomingAmountColumn", "outgoingDirectionValue" },
            errors.Keys.Order(StringComparer.Ordinal));
    }

    [Fact]
    public void Missing_amount_mode_values_are_reported()
    {
        var errors = ImportMappingValidator.FindErrors(
            new ImportMapping(0, 1, "yyyy-MM-dd", ImportAmountMode.SeparateIncomingOutgoing),
            5);

        Assert.Equal(
            new[] { "incomingAmountColumn", "outgoingAmountColumn" },
            errors.Keys.Order(StringComparer.Ordinal));
    }

    [Theory]
    [InlineData((ImportAmountMode)99, IncomingSign.Positive, "amountMode")]
    [InlineData(ImportAmountMode.Signed, (IncomingSign)99, "incomingSign")]
    public void Undefined_choices_are_reported(
        ImportAmountMode mode,
        IncomingSign sign,
        string field)
    {
        var errors = ImportMappingValidator.FindErrors(
            Signed() with { AmountMode = mode, IncomingSign = sign },
            5);

        Assert.Contains(field, errors.Keys);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    [InlineData("CR")]
    [InlineData("Account 12345678")]
    [InlineData("4111111111111111")]
    public void An_unusable_direction_value_is_reported(string? outgoing)
    {
        var errors = ImportMappingValidator.FindErrors(Directional("CR", outgoing), 5);

        Assert.Equal(["outgoingDirectionValue"], errors.Keys);
    }

    [Fact]
    public void A_direction_value_is_limited_to_one_hundred_characters()
    {
        var errors = ImportMappingValidator.FindErrors(Directional(new string('c', 101), "DR"), 5);

        Assert.Equal(["incomingDirectionValue"], errors.Keys);
    }

    [Fact]
    public void Both_direction_values_reject_financial_identifiers()
    {
        var errors = ImportMappingValidator.FindErrors(
            Directional("4111111111111111", "Account 12345678"),
            5);

        Assert.Equal(
            new[] { "incomingDirectionValue", "outgoingDirectionValue" },
            errors.Keys.Order(StringComparer.Ordinal));
        Assert.All(errors.Values, messages =>
            Assert.Equal(["Do not include account or card numbers."], messages));
    }

    [Fact]
    public void Validate_throws_with_every_failing_field_and_the_existing_field_category()
    {
        var exception = Assert.Throws<ImportValidationException>(() => ImportMappingValidator.Validate(
            Signed() with { BalanceColumn = 5 },
            4));

        Assert.Equal("InvalidMapping", exception.Code);
        Assert.Equal("Columns", exception.Field);
        Assert.Equal(["balanceColumn"], exception.FieldErrors.Keys);
    }

    private static ImportMapping Signed() =>
        new(
            0,
            1,
            "yyyy-MM-dd",
            ImportAmountMode.Signed,
            SignedAmountColumn: 2,
            IncomingSign: IncomingSign.Positive);

    private static ImportMapping Directional(string? incoming, string? outgoing) =>
        new(
            0,
            1,
            "yyyy-MM-dd",
            ImportAmountMode.AmountWithDirection,
            AmountColumn: 2,
            DirectionColumn: 3,
            IncomingDirectionValue: incoming,
            OutgoingDirectionValue: outgoing);
}

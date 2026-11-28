using Clutch.API.Application.Imports;

namespace Clutch.API.Tests.Unit.Imports;

public sealed class ImportMappingSettingsSerializerTests
{
    [Theory]
    [MemberData(nameof(Mappings))]
    public void Versioned_mapping_round_trips_all_configuration(ImportMapping mapping)
    {
        var json = ImportMappingSettingsSerializer.Serialize(mapping);

        var restored = ImportMappingSettingsSerializer.Deserialize(
            ImportMappingSettingsSerializer.CurrentSchemaVersion,
            json);

        Assert.Equal(mapping, restored);
    }

    [Theory]
    [InlineData(0, """{"dateColumn":0}""")]
    [InlineData(2, """{"dateColumn":0}""")]
    [InlineData(1, "{")]
    [InlineData(1, "null")]
    [InlineData(1, "[]")]
    [InlineData(1, """{"dateColumn":0}""")]
    // A missing date column must not silently read as the first column.
    [InlineData(1, """{"descriptionColumn":1,"dateFormat":"yyyy-MM-dd","amountMode":"Signed","signedAmountColumn":2,"incomingSign":"Positive","numberFormat":"dot-decimal-comma-grouping"}""")]
    [InlineData(1, """{"dateColumn":0,"descriptionColumn":1,"dateFormat":"yyyy-MM-dd","amountMode":"Signed","signedAmountColumn":2,"incomingSign":"Positive"}""")]
    [InlineData(1, """{"dateColumn":0,"descriptionColumn":1,"dateFormat":"yyyy-MM-dd","amountMode":"Signed","signedAmountColumn":2,"incomingSign":"Positive","numberFormat":"dot-decimal-comma-grouping","balanceColumn":-1}""")]
    public void Unsupported_or_invalid_settings_are_unreadable_without_throwing(
        int schemaVersion,
        string settingsJson) =>
        Assert.Null(ImportMappingSettingsSerializer.Deserialize(schemaVersion, settingsJson));

    [Fact]
    public void Legacy_settings_without_a_balance_column_deserialize_with_no_balance_column()
    {
        const string legacyJson = """{"dateColumn":0,"descriptionColumn":1,"dateFormat":"yyyy-MM-dd","amountMode":"Signed","signedAmountColumn":2,"incomingSign":"Positive","numberFormat":"dot-decimal-comma-grouping"}""";

        var restored = ImportMappingSettingsSerializer.Deserialize(
            ImportMappingSettingsSerializer.CurrentSchemaVersion,
            legacyJson);

        Assert.NotNull(restored);
        Assert.Null(restored.BalanceColumn);
    }

    [Fact]
    public void An_invalid_mapping_cannot_be_serialized() =>
        Assert.Throws<ImportValidationException>(() => ImportMappingSettingsSerializer.Serialize(
            new ImportMapping(0, 1, "yyyy-MM-dd", ImportAmountMode.Signed)));

    public static IEnumerable<object[]> Mappings =>
    [
        [
            new ImportMapping(
                0,
                1,
                "yyyy-MM-dd",
                ImportAmountMode.Signed,
                SignedAmountColumn: 2,
                IncomingSign: IncomingSign.Negative,
                NumberFormat: "dot-decimal-comma-grouping",
                BalanceColumn: 3),
        ],
        [
            new ImportMapping(
                1,
                2,
                "dd/MM/yyyy",
                ImportAmountMode.SeparateIncomingOutgoing,
                IncomingAmountColumn: 3,
                OutgoingAmountColumn: 4,
                NumberFormat: "comma-decimal-dot-grouping"),
        ],
        [
            new ImportMapping(
                0,
                1,
                "yyyyMMdd",
                ImportAmountMode.AmountWithDirection,
                AmountColumn: 2,
                DirectionColumn: 3,
                IncomingDirectionValue: "CR",
                OutgoingDirectionValue: "DR",
                NumberFormat: "dot-decimal-comma-grouping"),
        ],
    ];
}

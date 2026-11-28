using System.Text.Json;

namespace Clutch.API.Application.Imports;

public static class ImportMappingSettingsSerializer
{
    public const int CurrentSchemaVersion = 1;

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public static string Serialize(ImportMapping mapping)
    {
        if (string.IsNullOrWhiteSpace(mapping.NumberFormat))
        {
            throw new ImportValidationException(
                "InvalidMapping",
                "The number format is invalid.",
                field: "NumberFormat");
        }

        ImportMappingValidator.Validate(mapping, int.MaxValue);
        return JsonSerializer.Serialize(mapping, JsonOptions);
    }

    /// <summary>Returns null when the stored values cannot be read.</summary>
    public static ImportMapping? Deserialize(int schemaVersion, string settingsJson) =>
        schemaVersion == CurrentSchemaVersion
            ? ImportMappingValidator.Parse(settingsJson).Mapping
            : null;
}

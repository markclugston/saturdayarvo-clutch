using System.Text.Json;

namespace Clutch.API.Application.Imports;

public static class ImportMappingSerializer
{
    public const int CurrentSchemaVersion = 1;

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public static string Serialize(ImportMapping mapping)
    {
        ImportMappingValidator.Validate(mapping, int.MaxValue);
        return JsonSerializer.Serialize(mapping, JsonOptions);
    }

    /// <summary>Returns null when the stored values cannot be read.</summary>
    public static ImportMapping? Deserialize(int schemaVersion, string mappingJson) =>
        schemaVersion == CurrentSchemaVersion
            ? ImportMappingValidator.Parse(mappingJson).Mapping
            : null;
}

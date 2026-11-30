using System.Text.Json;

namespace Clutch.API.Tests;

/// <summary>Reads a sample set shared with the browser tests (src/clutch-web/src/test).</summary>
internal static class ParitySamples
{
    public static T Read<T>(string fileName) =>
        JsonSerializer.Deserialize<T>(
            File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Samples", fileName)),
            new JsonSerializerOptions(JsonSerializerDefaults.Web))!;
}

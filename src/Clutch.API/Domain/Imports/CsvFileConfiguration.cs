namespace Clutch.API.Domain.Imports;

/// <summary>A named configuration for reading a CSV. Only a user's own configuration can change.</summary>
public sealed class CsvFileConfiguration
{
    private CsvFileConfiguration()
    {
    }

    private CsvFileConfiguration(
        Guid id,
        string? ownerUserId,
        string name,
        int schemaVersion,
        string mappingJson,
        DateTimeOffset createdAtUtc)
    {
        if (id == Guid.Empty)
        {
            throw Invalid();
        }

        Id = id;
        OwnerUserId = ownerUserId;
        SetValues(name, schemaVersion, mappingJson);
        CreatedAtUtc = createdAtUtc;
        Version = 1;
    }

    public Guid Id { get; private set; }

    /// <summary>Null for a system configuration, which is available to every user and permanent.</summary>
    public string? OwnerUserId { get; private set; }

    public string Name { get; private set; } = string.Empty;

    /// <summary>What no two visible configurations may share: see <see cref="Shared.NameKey"/>.</summary>
    public string NameKey { get; private set; } = string.Empty;

    public int SchemaVersion { get; private set; }

    public string MappingJson { get; private set; } = string.Empty;

    public DateTimeOffset CreatedAtUtc { get; private set; }

    /// <summary>Counts updates, so a change made from older values can be refused.</summary>
    public int Version { get; private set; }

    public bool IsSystem => OwnerUserId is null;

    public static CsvFileConfiguration CreateUserConfiguration(
        string ownerUserId,
        string name,
        int schemaVersion,
        string mappingJson,
        DateTimeOffset createdAtUtc)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(ownerUserId);
        return new CsvFileConfiguration(
            Guid.NewGuid(),
            ownerUserId,
            name,
            schemaVersion,
            mappingJson,
            createdAtUtc);
    }

    public static CsvFileConfiguration CreateSystemConfiguration(
        Guid id,
        string name,
        int schemaVersion,
        string mappingJson,
        DateTimeOffset createdAtUtc) =>
        new(id, null, name, schemaVersion, mappingJson, createdAtUtc);

    public void Update(string name, int schemaVersion, string mappingJson)
    {
        if (IsSystem)
        {
            throw new InvalidOperationException("A system CSV file configuration cannot be changed.");
        }

        SetValues(name, schemaVersion, mappingJson);
        Version++;
    }

    // Checks every value before assigning any, so a rejected change leaves the configuration as it was.
    private void SetValues(string name, int schemaVersion, string mappingJson)
    {
        if (CsvFileConfigurationName.Validate(name) is not null
            || schemaVersion <= 0
            || string.IsNullOrWhiteSpace(mappingJson))
        {
            throw Invalid();
        }

        Name = name.Trim();
        NameKey = Shared.NameKey.For(Name);
        SchemaVersion = schemaVersion;
        MappingJson = mappingJson;
    }

    private static ArgumentException Invalid() => new("The CSV file configuration is invalid.");
}

namespace Clutch.API.Domain.Imports;

/// <summary>A named configuration for reading a CSV. Immutable once created.</summary>
public sealed class ImportSetting
{
    private ImportSetting()
    {
    }

    private ImportSetting(
        Guid id,
        string? ownerUserId,
        string name,
        int schemaVersion,
        string settingsJson,
        DateTimeOffset createdAtUtc)
    {
        if (id == Guid.Empty
            || ImportSettingName.Validate(name) is not null
            || schemaVersion <= 0
            || string.IsNullOrWhiteSpace(settingsJson))
        {
            throw new ArgumentException("The import setting is invalid.");
        }

        Id = id;
        OwnerUserId = ownerUserId;
        Name = name.Trim();
        SchemaVersion = schemaVersion;
        SettingsJson = settingsJson;
        CreatedAtUtc = createdAtUtc;
    }

    public Guid Id { get; private set; }

    /// <summary>Null for a system setting, which is available to every user and permanent.</summary>
    public string? OwnerUserId { get; private set; }

    public string Name { get; private set; } = string.Empty;

    public int SchemaVersion { get; private set; }

    public string SettingsJson { get; private set; } = string.Empty;

    public DateTimeOffset CreatedAtUtc { get; private set; }

    public bool IsSystem => OwnerUserId is null;

    public static ImportSetting CreateUserSetting(
        string ownerUserId,
        string name,
        int schemaVersion,
        string settingsJson,
        DateTimeOffset createdAtUtc)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(ownerUserId);
        return new ImportSetting(
            Guid.NewGuid(),
            ownerUserId,
            name,
            schemaVersion,
            settingsJson,
            createdAtUtc);
    }

    public static ImportSetting CreateSystemSetting(
        Guid id,
        string name,
        int schemaVersion,
        string settingsJson,
        DateTimeOffset createdAtUtc) =>
        new(id, null, name, schemaVersion, settingsJson, createdAtUtc);
}

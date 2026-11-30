using Clutch.API.Api.ProblemDetails;
using Clutch.API.Domain.Audit;
using Clutch.API.Domain.Imports;
using Clutch.API.Domain.Shared;
using Clutch.API.Infrastructure.Persistence;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace Clutch.API.Application.Imports;

/// <summary>
/// CSV file configurations. A user sees the system configurations and their own; anything else is
/// reported as unavailable.
/// </summary>
public sealed class CsvFileConfigurationService(
    AppDbContext dbContext,
    TimeProvider timeProvider,
    ILogger<CsvFileConfigurationService> logger)
{
    public const string UnavailableCode = "CsvFileConfigurationUnavailable";
    public const string NameTakenCode = "CsvFileConfigurationNameTaken";
    public const string ChangedCode = "CsvFileConfigurationChanged";
    private const string NameIndexName = "IX_CsvFileConfigurations_OwnerUserId_NameKey";
    private const int MaximumDeleteAttempts = 3;

    public async Task<CsvFileConfigurationsResponse> ListAsync(
        string ownerUserId,
        Guid accountId,
        CancellationToken cancellationToken)
    {
        var result = await dbContext.Accounts
            .AsNoTracking()
            .Where(account => account.Id == accountId && account.OwnerUserId == ownerUserId)
            .Select(account => new
            {
                account.CsvFileConfigurationId,
                // System configurations first; the name column's collation orders ignoring case.
                Configurations = dbContext.CsvFileConfigurations
                    .Where(configuration =>
                        configuration.OwnerUserId == null || configuration.OwnerUserId == ownerUserId)
                    .OrderBy(configuration => configuration.OwnerUserId != null)
                    .ThenBy(configuration => configuration.Name)
                    .Select(configuration => new
                    {
                        configuration.Id,
                        configuration.Name,
                        IsSystem = configuration.OwnerUserId == null,
                        configuration.Version,
                        configuration.SchemaVersion,
                        configuration.MappingJson,
                    })
                    .ToList(),
            })
            .SingleOrDefaultAsync(cancellationToken);
        if (result is null)
        {
            throw new ApiProblemException(
                StatusCodes.Status404NotFound,
                "Account not found.",
                "The account does not exist or is not available to this user.");
        }

        var configurations = result.Configurations
            .Select(configuration => new CsvFileConfigurationResponse(
                configuration.Id,
                configuration.Name,
                configuration.IsSystem,
                configuration.Version,
                ImportMappingSerializer.Deserialize(configuration.SchemaVersion, configuration.MappingJson)))
            .ToArray();
        return new CsvFileConfigurationsResponse(
            configurations.Any(configuration => configuration.Id == result.CsvFileConfigurationId)
                ? result.CsvFileConfigurationId
                : null,
            configurations);
    }

    public Task<CsvFileConfiguration?> FindVisibleAsync(
        string ownerUserId,
        Guid configurationId,
        CancellationToken cancellationToken) =>
        Visible(ownerUserId)
            .AsNoTracking()
            .SingleOrDefaultAsync(configuration => configuration.Id == configurationId, cancellationToken);

    /// <summary>
    /// Whether a visible configuration other than the one being updated has the name, apart from
    /// letter case (<see cref="NameKey"/>).
    /// </summary>
    public Task<bool> NameExistsAsync(
        string ownerUserId,
        string trimmedName,
        Guid? updatedConfigurationId,
        CancellationToken cancellationToken)
    {
        var others = Visible(ownerUserId);
        if (updatedConfigurationId is { } updatedId)
        {
            others = others.Where(configuration => configuration.Id != updatedId);
        }

        var key = NameKey.For(trimmedName);
        return others.AnyAsync(configuration => configuration.NameKey == key, cancellationToken);
    }

    /// <summary>
    /// Writes a validated change and its audit row within the caller's transaction, which must be
    /// rolled back when the change is rejected. Only the user's own configuration can be updated.
    /// </summary>
    public async Task<CsvFileConfigurationSaveResult> SaveAsync(
        string ownerUserId,
        CsvFileConfigurationChange change,
        CancellationToken cancellationToken)
    {
        var mappingJson = ImportMappingSerializer.Serialize(change.Mapping);
        var now = timeProvider.GetUtcNow();
        CsvFileConfiguration configuration;
        CsvFileConfigurationSaveStatus status;
        string eventCode;
        string description;
        if (change.UpdatedConfigurationId is { } updatedId)
        {
            var stored = await dbContext.CsvFileConfigurations.SingleOrDefaultAsync(
                candidate => candidate.Id == updatedId && candidate.OwnerUserId == ownerUserId,
                cancellationToken);
            if (stored is null)
            {
                return new(CsvFileConfigurationSaveStatus.Unavailable);
            }

            if (stored.Version != change.Version)
            {
                return new(CsvFileConfigurationSaveStatus.Changed);
            }

            if (await NameExistsAsync(ownerUserId, change.Name, updatedId, cancellationToken))
            {
                return new(CsvFileConfigurationSaveStatus.NameTaken);
            }

            if (stored.Name == change.Name
                && ImportMappingSerializer.Deserialize(stored.SchemaVersion, stored.MappingJson)
                    == change.Mapping)
            {
                return new(CsvFileConfigurationSaveStatus.Unchanged, updatedId);
            }

            var previousName = stored.Name;
            stored.Update(change.Name, ImportMappingSerializer.CurrentSchemaVersion, mappingJson);
            configuration = stored;
            status = CsvFileConfigurationSaveStatus.Updated;
            eventCode = Audit.CsvFileConfigurationUpdated;
            description = $"CSV file configuration {stored.Id} named {stored.Name} was updated."
                + (previousName == stored.Name ? string.Empty : $" It was named {previousName}.");
        }
        else
        {
            if (await NameExistsAsync(ownerUserId, change.Name, null, cancellationToken))
            {
                return new(CsvFileConfigurationSaveStatus.NameTaken);
            }

            configuration = CsvFileConfiguration.CreateUserConfiguration(
                ownerUserId,
                change.Name,
                ImportMappingSerializer.CurrentSchemaVersion,
                mappingJson,
                now);
            dbContext.CsvFileConfigurations.Add(configuration);
            status = CsvFileConfigurationSaveStatus.Created;
            eventCode = Audit.CsvFileConfigurationCreated;
            description =
                $"CSV file configuration {configuration.Id} named {configuration.Name} was created.";
        }

        dbContext.Audits.Add(new Audit(ownerUserId, now, eventCode, description));
        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            // Another request updated or deleted it after it was read.
            return new(CsvFileConfigurationSaveStatus.Changed);
        }
        catch (DbUpdateException exception) when (IsNameTaken(exception))
        {
            // Another request saved the name after the check above.
            return new(CsvFileConfigurationSaveStatus.NameTaken);
        }

        return new(status, configuration.Id);
    }

    /// <summary>Whether a save failed on the unique configuration name of one owner.</summary>
    public static bool IsNameTaken(DbUpdateException exception) =>
        exception.InnerException is SqlException { Number: 2601 or 2627 } sql
        && sql.Message.Contains(NameIndexName, StringComparison.Ordinal);

    public async Task DeleteAsync(
        string ownerUserId,
        Guid configurationId,
        CancellationToken cancellationToken)
    {
        var startedAtTimestamp = ImportMetrics.StartConfigurationOperation();
        var outcome = "failed";
        try
        {
            for (var attempt = 1; ; attempt++)
            {
                dbContext.ChangeTracker.Clear();
                var configuration = await Visible(ownerUserId)
                    .SingleOrDefaultAsync(candidate => candidate.Id == configurationId, cancellationToken);
                if (configuration is null)
                {
                    outcome = "not_found";
                    throw NotFound();
                }

                if (configuration.IsSystem)
                {
                    outcome = "system";
                    throw new ApiProblemException(
                        StatusCodes.Status403Forbidden,
                        "System CSV file configurations cannot be deleted.",
                        "This configuration is available to every user and cannot be changed.",
                        new Dictionary<string, string[]> { ["code"] = ["SystemCsvFileConfiguration"] });
                }

                // One save: the configuration and its audit row commit together, and the foreign key
                // blanks every account that remembers the configuration.
                dbContext.CsvFileConfigurations.Remove(configuration);
                dbContext.Audits.Add(new Audit(
                    ownerUserId,
                    timeProvider.GetUtcNow(),
                    Audit.CsvFileConfigurationDeleted,
                    $"CSV file configuration {configuration.Id} named {configuration.Name} was deleted."));
                try
                {
                    await dbContext.SaveChangesAsync(cancellationToken);
                    break;
                }
                catch (DbUpdateConcurrencyException) when (attempt < MaximumDeleteAttempts)
                {
                    // Another request updated or removed it first, so read it again.
                }
            }

            outcome = "success";
            logger.LogInformation(
                "CSV file configuration {CsvFileConfigurationId} was deleted.",
                configurationId);
        }
        finally
        {
            ImportMetrics.RecordConfigurationDelete(outcome, startedAtTimestamp);
        }
    }

    private IQueryable<CsvFileConfiguration> Visible(string ownerUserId) =>
        dbContext.CsvFileConfigurations.Where(configuration =>
            configuration.OwnerUserId == null || configuration.OwnerUserId == ownerUserId);

    private static ApiProblemException NotFound() =>
        new(
            StatusCodes.Status404NotFound,
            "CSV file configuration not found.",
            "This CSV file configuration no longer exists.",
            new Dictionary<string, string[]> { ["code"] = [UnavailableCode] });
}

/// <summary>
/// The configuration a review request asks for, as received: a saved ID, or a name and values to
/// save, optionally with the configuration they were changed from and its version.
/// </summary>
public sealed record CsvFileConfigurationSelection(
    string? ConfigurationId,
    string? ConfigurationName,
    string? MappingJson,
    string? ConfigurationVersion = null)
{
    public static CsvFileConfigurationSelection Saved(Guid configurationId) =>
        new(configurationId.ToString(), null, null);
}

/// <summary>
/// A validated, trimmed name and values to save: a new configuration, or an update of the user
/// configuration with the given ID while it is still at <see cref="Version"/>.
/// </summary>
public sealed record CsvFileConfigurationChange(
    Guid? UpdatedConfigurationId,
    int Version,
    string Name,
    ImportMapping Mapping);

public enum CsvFileConfigurationSaveStatus
{
    Created,
    Updated,
    Unchanged,
    NameTaken,
    Unavailable,
    Changed,
}

/// <summary><see cref="ConfigurationId"/> is empty when the change was rejected.</summary>
public sealed record CsvFileConfigurationSaveResult(
    CsvFileConfigurationSaveStatus Status,
    Guid ConfigurationId = default)
{
    public bool IsRejected => Status is CsvFileConfigurationSaveStatus.NameTaken
        or CsvFileConfigurationSaveStatus.Unavailable
        or CsvFileConfigurationSaveStatus.Changed;
}

public sealed record CsvFileConfigurationsResponse(
    Guid? RememberedConfigurationId,
    IReadOnlyList<CsvFileConfigurationResponse> Configurations);

/// <summary><see cref="Mapping"/> is null when the stored values cannot be read.</summary>
public sealed record CsvFileConfigurationResponse(
    Guid Id,
    string Name,
    bool IsSystem,
    int Version,
    ImportMapping? Mapping);

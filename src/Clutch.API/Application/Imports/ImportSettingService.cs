using Clutch.API.Api.ProblemDetails;
using Clutch.API.Domain.Audit;
using Clutch.API.Domain.Imports;
using Clutch.API.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Clutch.API.Application.Imports;

/// <summary>
/// Named import settings. A user sees the system settings and their own; anything else is
/// reported as unavailable.
/// </summary>
public sealed class ImportSettingService(
    AppDbContext dbContext,
    TimeProvider timeProvider,
    ILogger<ImportSettingService> logger)
{
    public const string UnavailableCode = "ImportSettingUnavailable";

    public async Task<ImportSettingsResponse> ListAsync(
        string ownerUserId,
        Guid accountId,
        CancellationToken cancellationToken)
    {
        var result = await dbContext.Accounts
            .AsNoTracking()
            .Where(account => account.Id == accountId && account.OwnerUserId == ownerUserId)
            .Select(account => new
            {
                account.ImportSettingId,
                // System settings first; the name column's collation orders ignoring case.
                Settings = dbContext.ImportSettings
                    .Where(setting => setting.OwnerUserId == null || setting.OwnerUserId == ownerUserId)
                    .OrderBy(setting => setting.OwnerUserId != null)
                    .ThenBy(setting => setting.Name)
                    .Select(setting => new
                    {
                        setting.Id,
                        setting.Name,
                        IsSystem = setting.OwnerUserId == null,
                        setting.SchemaVersion,
                        setting.SettingsJson,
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

        var settings = result.Settings
            .Select(setting => new ImportSettingResponse(
                setting.Id,
                setting.Name,
                setting.IsSystem,
                ImportMappingSettingsSerializer.Deserialize(setting.SchemaVersion, setting.SettingsJson)))
            .ToArray();
        return new ImportSettingsResponse(
            settings.Any(setting => setting.Id == result.ImportSettingId) ? result.ImportSettingId : null,
            settings);
    }

    public Task<ImportSetting?> FindVisibleAsync(
        string ownerUserId,
        Guid settingId,
        CancellationToken cancellationToken) =>
        Visible(ownerUserId)
            .AsNoTracking()
            .SingleOrDefaultAsync(setting => setting.Id == settingId, cancellationToken);

    /// <summary>Compared by the name column's collation, so letter case is ignored.</summary>
    public Task<bool> NameExistsAsync(
        string ownerUserId,
        string trimmedName,
        CancellationToken cancellationToken) =>
        Visible(ownerUserId).AnyAsync(setting => setting.Name == trimmedName, cancellationToken);

    public async Task DeleteAsync(
        string ownerUserId,
        Guid settingId,
        CancellationToken cancellationToken)
    {
        var startedAtTimestamp = ImportMetrics.StartSettingOperation();
        var outcome = "failed";
        try
        {
            dbContext.ChangeTracker.Clear();
            var setting = await Visible(ownerUserId)
                .SingleOrDefaultAsync(candidate => candidate.Id == settingId, cancellationToken);
            if (setting is null)
            {
                outcome = "not_found";
                throw NotFound();
            }

            if (setting.IsSystem)
            {
                outcome = "system";
                throw new ApiProblemException(
                    StatusCodes.Status403Forbidden,
                    "System import settings cannot be deleted.",
                    "This setting is available to every user and cannot be changed.",
                    new Dictionary<string, string[]> { ["code"] = ["SystemImportSetting"] });
            }

            // One save: the setting and its audit row commit together, and the foreign key
            // blanks every account that remembers the setting.
            dbContext.ImportSettings.Remove(setting);
            dbContext.Audits.Add(new Audit(
                ownerUserId,
                timeProvider.GetUtcNow(),
                Audit.ImportSettingDeleted,
                $"Import setting {setting.Id} named {setting.Name} was deleted."));
            try
            {
                await dbContext.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateConcurrencyException)
            {
                // Another request removed it first.
                dbContext.ChangeTracker.Clear();
                outcome = "not_found";
                throw NotFound();
            }

            outcome = "success";
            logger.LogInformation("Import setting {ImportSettingId} was deleted.", settingId);
        }
        finally
        {
            ImportMetrics.RecordSettingDelete(outcome, startedAtTimestamp);
        }
    }

    private IQueryable<ImportSetting> Visible(string ownerUserId) =>
        dbContext.ImportSettings.Where(setting =>
            setting.OwnerUserId == null || setting.OwnerUserId == ownerUserId);

    private static ApiProblemException NotFound() =>
        new(
            StatusCodes.Status404NotFound,
            "Import setting not found.",
            "This import setting no longer exists.",
            new Dictionary<string, string[]> { ["code"] = [UnavailableCode] });
}

/// <summary>The settings a review request asks for, as received: a saved ID, or new values.</summary>
public sealed record ImportSettingSelection(string? SettingId, string? SettingName, string? MappingJson)
{
    public static ImportSettingSelection Saved(Guid settingId) => new(settingId.ToString(), null, null);
}

public sealed record ImportSettingsResponse(
    Guid? RememberedSettingId,
    IReadOnlyList<ImportSettingResponse> Settings);

/// <summary><see cref="Mapping"/> is null when the stored values cannot be read.</summary>
public sealed record ImportSettingResponse(
    Guid Id,
    string Name,
    bool IsSystem,
    ImportMapping? Mapping);

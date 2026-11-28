using Clutch.API.Application.Imports;
using Clutch.API.Domain.Imports;
using Clutch.API.Infrastructure.Imports;
using Clutch.API.Infrastructure.Persistence;
using Clutch.API.Tests.Integration.Accounts;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

namespace Clutch.API.Tests.Integration.Imports;

/// <summary>Saved settings and services for tests that review imports.</summary>
internal static class ImportSettingSeed
{
    // Saves the mapping as a new setting of the account's owner and returns its ID.
    public static async Task<Guid> ForAccountAsync(
        SqlServerFixture fixture,
        Guid accountId,
        ImportMapping mapping)
    {
        await using var scope = fixture.Factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var ownerUserId = await db.Accounts
            .Where(account => account.Id == accountId)
            .Select(account => account.OwnerUserId)
            .SingleAsync() ?? throw new InvalidOperationException("The account must have an owner.");
        var setting = ImportSetting.CreateUserSetting(
            ownerUserId,
            $"Seeded {Guid.NewGuid():N}",
            ImportMappingSettingsSerializer.CurrentSchemaVersion,
            ImportMappingSettingsSerializer.Serialize(mapping),
            DateTimeOffset.UtcNow);
        db.ImportSettings.Add(setting);
        await db.SaveChangesAsync();
        return setting.Id;
    }

    public static ImportSettingService SettingService(AppDbContext db) =>
        new(db, TimeProvider.System, NullLogger<ImportSettingService>.Instance);

    public static ImportReviewService ReviewService(AppDbContext db, IImportAttemptLimiter limiter)
    {
        var clock = TimeProvider.System;
        return new ImportReviewService(
            db,
            new CsvImportParser(),
            new AccountImportLease(db),
            new ImportAuditWriter(db, clock),
            limiter,
            SettingService(db),
            clock);
    }

    public static ConfirmImportService ConfirmService(AppDbContext db, IImportAttemptLimiter limiter)
    {
        var clock = TimeProvider.System;
        return new ConfirmImportService(
            db,
            new ImportAuditWriter(db, clock),
            ReviewService(db, limiter),
            new ImportStateService(db, clock, NullLogger<ImportStateService>.Instance),
            SettingService(db),
            clock,
            NullLogger<ConfirmImportService>.Instance);
    }
}

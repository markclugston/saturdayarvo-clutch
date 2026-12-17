using Clutch.API.Application.Categorisation;
using Clutch.API.Application.Imports;
using Clutch.API.Domain.Imports;
using Clutch.API.Infrastructure.Categorisation;
using Clutch.API.Infrastructure.Imports;
using Clutch.API.Infrastructure.Persistence;
using Clutch.API.Tests.Integration.Accounts;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

namespace Clutch.API.Tests.Integration.Imports;

/// <summary>Saved CSV file configurations and services for tests that review imports.</summary>
internal static class CsvFileConfigurationSeed
{
    // Saves the mapping as a new configuration of the account's owner and returns its ID.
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
        var configuration = CsvFileConfiguration.CreateUserConfiguration(
            ownerUserId,
            $"Seeded {Guid.NewGuid():N}",
            ImportMappingSerializer.CurrentSchemaVersion,
            ImportMappingSerializer.Serialize(mapping),
            DateTimeOffset.UtcNow);
        db.CsvFileConfigurations.Add(configuration);
        await db.SaveChangesAsync();
        return configuration.Id;
    }

    public static CsvFileConfigurationService ConfigurationService(AppDbContext db) =>
        new(db, TimeProvider.System, NullLogger<CsvFileConfigurationService>.Instance);

    public static ImportReviewService ReviewService(AppDbContext db, IImportAttemptLimiter limiter)
    {
        var clock = TimeProvider.System;
        return new ImportReviewService(
            db,
            new CsvImportParser(),
            new AccountImportLease(db),
            new ImportAuditWriter(db, clock),
            limiter,
            ConfigurationService(db),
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
            ConfigurationService(db),
            clock,
            new CategorisationWork(db, clock),
            new CategorisationSignal(),
            NullLogger<ConfirmImportService>.Instance);
    }
}

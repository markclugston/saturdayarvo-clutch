using Clutch.API.Domain.Audit;
using Clutch.API.Domain.Imports;
using Clutch.API.Domain.Shared;
using Clutch.API.Infrastructure.Identity;
using Clutch.API.Infrastructure.Persistence;
using Clutch.API.Tests.Integration.Accounts;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace Clutch.API.Tests.Integration.Persistence;

[Collection(SqlServerCollection.Name)]
public sealed class EditableCsvFileConfigurationsMigrationTests(SqlServerFixture fixture)
{
    private const string PrecedingMigration = "20261128192630_NamedImportSettings";
    private const string MappingJson = """{"dateColumn":2,"descriptionColumn":3,"dateFormat":"dd/MM/yyyy","amountMode":"SeparateIncomingOutgoing","signedAmountColumn":null,"incomingAmountColumn":6,"outgoingAmountColumn":5,"amountColumn":null,"directionColumn":null,"incomingSign":null,"incomingDirectionValue":null,"outgoingDirectionValue":null,"numberFormat":"dot-decimal-comma-grouping","balanceColumn":7}""";
    // RemoveImportNumberFormat takes the number format out of configurations, not out of reviews.
    private static readonly string UpgradedMappingJson =
        MappingJson.Replace("\"numberFormat\":\"dot-decimal-comma-grouping\",", string.Empty, StringComparison.Ordinal);
    private static readonly Guid BankwestId = new("6f0d8c0e-2b1a-4c55-9d53-0a6b4f0b7a11");
    private static readonly DateTimeOffset CreatedAt = new(2026, 11, 29, 1, 2, 3, TimeSpan.Zero);

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task Upgrade_keeps_every_configuration_selection_review_and_audit_row_under_the_new_names()
    {
        await WithDatabaseAsync(async connectionString =>
        {
            await using var dbContext = CreateDbContext(connectionString);
            await dbContext.Database.MigrateAsync(PrecedingMigration);
            var seed = await SeedPrecedingSchemaAsync(dbContext);

            await dbContext.Database.MigrateAsync();
            dbContext.ChangeTracker.Clear();

            var configurations = await dbContext.CsvFileConfigurations.AsNoTracking().ToListAsync();
            Assert.Equal(3, configurations.Count);
            var bankwest = configurations.Single(item => item.Id == BankwestId);
            Assert.Null(bankwest.OwnerUserId);
            Assert.Equal("Bankwest", bankwest.Name);
            Assert.Equal(UpgradedMappingJson, bankwest.MappingJson);
            Assert.Equal(1, bankwest.Version);
            var mine = configurations.Single(item => item.Id == seed.ConfigurationId);
            Assert.Equal(seed.OwnerUserId, mine.OwnerUserId);
            Assert.Equal("My Bank", mine.Name);
            Assert.Equal(1, mine.SchemaVersion);
            Assert.Equal(UpgradedMappingJson, mine.MappingJson);
            Assert.Equal(CreatedAt, mine.CreatedAtUtc);
            Assert.Equal(1, mine.Version);

            Assert.Equal(seed.ConfigurationId, await dbContext.Accounts
                .Where(item => item.Id == seed.AccountId)
                .Select(item => item.CsvFileConfigurationId)
                .SingleAsync());
            var saved = await dbContext.ImportReviews.AsNoTracking()
                .SingleAsync(item => item.Id == seed.SavedReviewId);
            Assert.Equal(seed.ConfigurationId, saved.CsvFileConfigurationId);
            Assert.Null(saved.NewCsvFileConfigurationName);
            var staged = await dbContext.ImportReviews.AsNoTracking()
                .SingleAsync(item => item.Id == seed.NewNameReviewId);
            Assert.Null(staged.CsvFileConfigurationId);
            Assert.Equal("Staged name", staged.NewCsvFileConfigurationName);
            Assert.Equal(MappingJson, staged.MappingJson);

            // Audit rows written before the rename keep their event code and description (AUD-001).
            var audit = await dbContext.Audits.AsNoTracking().SingleAsync(item => item.Id == seed.AuditId);
            Assert.Equal("ImportSettingCreated", audit.EventCode);
            Assert.Equal("Import setting before the rename.", audit.Description);

            Assert.Equal(0, await CountObjectsNamedAsync(dbContext, "%ImportSetting%"));
            Assert.Equal(
                [
                    "CK_CsvFileConfigurations_NonBlankName",
                    "CK_CsvFileConfigurations_SchemaVersion",
                    "CK_ImportReviews_CsvFileConfigurationSource",
                    "CsvFileConfigurations",
                    "FK_Accounts_CsvFileConfigurations_CsvFileConfigurationId",
                    "FK_CsvFileConfigurations_AspNetUsers_OwnerUserId",
                    "IX_Accounts_CsvFileConfigurationId",
                    // Moved from the name to its key by the later migration NameKeys.
                    "IX_CsvFileConfigurations_OwnerUserId_NameKey",
                    "PK_CsvFileConfigurations",
                ],
                await NamesLikeAsync(dbContext, "%CsvFileConfiguration%"));
            // Check constraints that were dropped and added again are still trusted by the server.
            Assert.Equal(0, await CountAsync(
                dbContext,
                $"SELECT COUNT(*) AS [Value] FROM sys.check_constraints WHERE [name] LIKE '%CsvFileConfiguration%' AND ([is_not_trusted] = 1 OR [is_disabled] = 1)"));
        });
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task Renamed_schema_still_enforces_names_sources_versions_and_blanking_on_delete()
    {
        await WithDatabaseAsync(async connectionString =>
        {
            await using var dbContext = CreateDbContext(connectionString);
            await dbContext.Database.MigrateAsync(PrecedingMigration);
            var seed = await SeedPrecedingSchemaAsync(dbContext);
            await dbContext.Database.MigrateAsync();

            // A row written without a version starts at 1.
            var addedId = Guid.NewGuid();
            await InsertConfigurationAsync(dbContext, addedId, seed.OwnerUserId, "Added");
            Assert.Equal(1, await dbContext.CsvFileConfigurations
                .Where(item => item.Id == addedId)
                .Select(item => item.Version)
                .SingleAsync());
            await Assert.ThrowsAsync<SqlException>(
                () => InsertConfigurationAsync(dbContext, Guid.NewGuid(), seed.OwnerUserId, "MY BANK"));
            await Assert.ThrowsAsync<SqlException>(
                () => InsertConfigurationAsync(dbContext, Guid.NewGuid(), null, "bankwest"));
            await Assert.ThrowsAsync<SqlException>(
                () => InsertConfigurationAsync(dbContext, Guid.NewGuid(), seed.OwnerUserId, "   "));
            await Assert.ThrowsAsync<SqlException>(
                () => InsertConfigurationAsync(dbContext, Guid.NewGuid(), "no-such-user", "Orphan"));
            await Assert.ThrowsAsync<SqlException>(() => dbContext.Database.ExecuteSqlInterpolatedAsync(
                $"UPDATE CsvFileConfigurations SET SchemaVersion = {0} WHERE Id = {addedId}"));
            await Assert.ThrowsAsync<SqlException>(() => dbContext.Database.ExecuteSqlInterpolatedAsync(
                $"UPDATE ImportReviews SET NewCsvFileConfigurationName = {"Both"} WHERE Id = {seed.SavedReviewId}"));
            await Assert.ThrowsAsync<SqlException>(() => dbContext.Database.ExecuteSqlInterpolatedAsync(
                $"UPDATE Accounts SET CsvFileConfigurationId = {Guid.NewGuid()} WHERE Id = {seed.AccountId}"));

            await dbContext.Database.ExecuteSqlInterpolatedAsync(
                $"DELETE FROM CsvFileConfigurations WHERE Id = {seed.ConfigurationId}");

            Assert.Null(await dbContext.Accounts.AsNoTracking()
                .Where(item => item.Id == seed.AccountId)
                .Select(item => item.CsvFileConfigurationId)
                .SingleAsync());
            // No foreign key: a review keeps the ID of a configuration that is later deleted.
            Assert.Equal(seed.ConfigurationId, await dbContext.ImportReviews.AsNoTracking()
                .Where(item => item.Id == seed.SavedReviewId)
                .Select(item => item.CsvFileConfigurationId)
                .SingleAsync());
        });
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task Downgrade_restores_the_old_names_and_keeps_data_updated_by_this_version()
    {
        await WithDatabaseAsync(async connectionString =>
        {
            await using var dbContext = CreateDbContext(connectionString);
            await dbContext.Database.MigrateAsync(PrecedingMigration);
            var seed = await SeedPrecedingSchemaAsync(dbContext);
            await dbContext.Database.MigrateAsync();
            dbContext.ChangeTracker.Clear();
            var configuration = await dbContext.CsvFileConfigurations
                .SingleAsync(item => item.Id == seed.ConfigurationId);
            configuration.Update("Renamed Bank", 1, MappingJson);
            var newAudit = new Audit(
                seed.OwnerUserId,
                DateTimeOffset.UtcNow,
                Audit.CsvFileConfigurationUpdated,
                "CSV file configuration updated by this version.");
            dbContext.Audits.Add(newAudit);
            await dbContext.SaveChangesAsync();

            await dbContext.Database.MigrateAsync(PrecedingMigration);

            Assert.Equal(0, await CountObjectsNamedAsync(dbContext, "%CsvFileConfiguration%"));
            Assert.Equal(
                [
                    "CK_ImportReviews_ImportSettingSource",
                    "CK_ImportSettings_NonBlankName",
                    "CK_ImportSettings_SchemaVersion",
                    "FK_Accounts_ImportSettings_ImportSettingId",
                    "FK_ImportSettings_AspNetUsers_OwnerUserId",
                    "IX_Accounts_ImportSettingId",
                    "IX_ImportSettings_OwnerUserId_Name",
                    "ImportSettings",
                    "PK_ImportSettings",
                ],
                await NamesLikeAsync(dbContext, "%ImportSetting%"));
            Assert.Equal(0, await CountAsync(
                dbContext,
                $"SELECT COUNT(*) AS [Value] FROM sys.columns WHERE [object_id] = OBJECT_ID(N'dbo.ImportSettings') AND [name] = 'Version'"));
            Assert.Equal(2, await CountAsync(dbContext, $"SELECT COUNT(*) AS [Value] FROM ImportSettings"));
            Assert.Equal(1, await CountAsync(
                dbContext,
                $"SELECT COUNT(*) AS [Value] FROM ImportSettings WHERE Id = {seed.ConfigurationId} AND Name = {"Renamed Bank"} AND SettingsJson = {MappingJson}"));
            Assert.Equal(1, await CountAsync(
                dbContext,
                $"SELECT COUNT(*) AS [Value] FROM Accounts WHERE Id = {seed.AccountId} AND ImportSettingId = {seed.ConfigurationId}"));
            Assert.Equal(1, await CountAsync(
                dbContext,
                $"SELECT COUNT(*) AS [Value] FROM ImportReviews WHERE Id = {seed.SavedReviewId} AND ImportSettingId = {seed.ConfigurationId}"));
            Assert.Equal(1, await CountAsync(
                dbContext,
                $"SELECT COUNT(*) AS [Value] FROM ImportReviews WHERE Id = {seed.NewNameReviewId} AND NewImportSettingName = {"Staged name"}"));
            Assert.Equal(2, await CountAsync(
                dbContext,
                $"SELECT COUNT(*) AS [Value] FROM Audit WHERE Id IN ({seed.AuditId}, {newAudit.Id})"));
            Assert.Equal(1, await CountAsync(
                dbContext,
                $"SELECT COUNT(*) AS [Value] FROM Audit WHERE Id = {newAudit.Id} AND EventCode = {"CsvFileConfigurationUpdated"}"));

            await dbContext.Database.MigrateAsync();
            dbContext.ChangeTracker.Clear();

            var restored = await dbContext.CsvFileConfigurations.AsNoTracking()
                .SingleAsync(item => item.Id == seed.ConfigurationId);
            Assert.Equal("Renamed Bank", restored.Name);
            // Only version numbers are lost by a rollback.
            Assert.Equal(1, restored.Version);
        });
    }

    private static Task<int> CountAsync(AppDbContext dbContext, FormattableString query) =>
        dbContext.Database.SqlQuery<int>(query).SingleAsync();

    // Tables, constraints, indexes and columns, which is everything a rename has to reach.
    private static Task<int> CountObjectsNamedAsync(AppDbContext dbContext, string pattern) =>
        CountAsync(
            dbContext,
            $"SELECT (SELECT COUNT(*) FROM sys.objects WHERE [name] LIKE {pattern}) + (SELECT COUNT(*) FROM sys.indexes WHERE [name] LIKE {pattern}) + (SELECT COUNT(*) FROM sys.columns WHERE [name] LIKE {pattern}) AS [Value]");

    private static async Task<List<string>> NamesLikeAsync(AppDbContext dbContext, string pattern)
    {
        var names = await dbContext.Database
            .SqlQuery<string>(
                $"SELECT [name] AS [Value] FROM sys.objects WHERE [name] LIKE {pattern} UNION SELECT [name] AS [Value] FROM sys.indexes WHERE [name] LIKE {pattern}")
            .ToListAsync();
        return names.Order(StringComparer.Ordinal).ToList();
    }

    private static Task InsertConfigurationAsync(
        AppDbContext dbContext,
        Guid id,
        string? ownerUserId,
        string name) =>
        dbContext.Database.ExecuteSqlInterpolatedAsync(
            $"INSERT INTO CsvFileConfigurations (Id, OwnerUserId, Name, NameKey, SchemaVersion, MappingJson, CreatedAtUtc) VALUES ({id}, {ownerUserId}, {name}, {NameKey.For(name)}, {1}, {MappingJson}, {DateTimeOffset.UtcNow})");

    private static async Task<Seed> SeedPrecedingSchemaAsync(AppDbContext dbContext)
    {
        var ownerUserId = Guid.NewGuid().ToString("N");
        var email = $"{ownerUserId}@example.test";
        dbContext.Users.Add(new ApplicationUser
        {
            Id = ownerUserId,
            UserName = email,
            NormalizedUserName = email.ToUpperInvariant(),
            Email = email,
            NormalizedEmail = email.ToUpperInvariant(),
            EmailConfirmed = true,
            SecurityStamp = Guid.NewGuid().ToString("N"),
            ConcurrencyStamp = Guid.NewGuid().ToString("N"),
        });
        var audit = new Audit(
            ownerUserId,
            DateTimeOffset.UtcNow,
            "ImportSettingCreated",
            "Import setting before the rename.");
        dbContext.Audits.Add(audit);
        await dbContext.SaveChangesAsync();

        var configurationId = Guid.NewGuid();
        var accountId = Guid.NewGuid();
        var secondAccountId = Guid.NewGuid();
        var savedReviewId = Guid.NewGuid();
        var newNameReviewId = Guid.NewGuid();
        var now = DateTimeOffset.UtcNow;
        // SQL, because the current model uses names the preceding schema lacks.
        await dbContext.Database.ExecuteSqlInterpolatedAsync(
            $"INSERT INTO ImportSettings (Id, OwnerUserId, Name, SchemaVersion, SettingsJson, CreatedAtUtc) VALUES ({configurationId}, {ownerUserId}, {"My Bank"}, {1}, {MappingJson}, {CreatedAt})");
        await dbContext.Database.ExecuteSqlInterpolatedAsync(
            $"INSERT INTO Accounts (Id, OwnerUserId, Description, CurrencyCode, ImportSettingId) VALUES ({accountId}, {ownerUserId}, {"Remembers"}, {"AUD"}, {configurationId})");
        await dbContext.Database.ExecuteSqlInterpolatedAsync(
            $"INSERT INTO Accounts (Id, OwnerUserId, Description, CurrencyCode) VALUES ({secondAccountId}, {ownerUserId}, {"Staged"}, {"AUD"})");
        await dbContext.Database.ExecuteSqlInterpolatedAsync(
            $"INSERT INTO ImportReviews (Id, AccountId, ActingUserId, State, CreatedAtUtc, ExpiresAtUtc, SchemaVersion, MappingJson, DuplicateConfirmationRequired, ImportSettingId) VALUES ({savedReviewId}, {accountId}, {ownerUserId}, {"Ready"}, {now}, {now.AddMinutes(5)}, {1}, {MappingJson}, {false}, {configurationId})");
        await dbContext.Database.ExecuteSqlInterpolatedAsync(
            $"INSERT INTO ImportReviews (Id, AccountId, ActingUserId, State, CreatedAtUtc, ExpiresAtUtc, SchemaVersion, MappingJson, DuplicateConfirmationRequired, NewImportSettingName) VALUES ({newNameReviewId}, {secondAccountId}, {ownerUserId}, {"Ready"}, {now}, {now.AddMinutes(5)}, {1}, {MappingJson}, {false}, {"Staged name"})");
        return new Seed(ownerUserId, configurationId, accountId, savedReviewId, newNameReviewId, audit.Id);
    }

    private static AppDbContext CreateDbContext(string connectionString) =>
        new(new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlServer(connectionString)
            .Options);

    private async Task WithDatabaseAsync(Func<string, Task> action)
    {
        var databaseName = $"EditableConfigurations_{Guid.NewGuid():N}";
        var adminConnectionString = new SqlConnectionStringBuilder(fixture.ConnectionString)
        {
            InitialCatalog = "master",
        };
        var targetConnectionString = new SqlConnectionStringBuilder(fixture.ConnectionString)
        {
            InitialCatalog = databaseName,
        };

        await using (var connection = new SqlConnection(adminConnectionString.ConnectionString))
        {
            await connection.OpenAsync();
            await using var command = connection.CreateCommand();
            command.CommandText = $"CREATE DATABASE [{databaseName}]";
            await command.ExecuteNonQueryAsync();
        }

        try
        {
            await action(targetConnectionString.ConnectionString);
        }
        finally
        {
            await using var connection = new SqlConnection(adminConnectionString.ConnectionString);
            await connection.OpenAsync();
            await using var command = connection.CreateCommand();
            command.CommandText =
                $"ALTER DATABASE [{databaseName}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE [{databaseName}]";
            await command.ExecuteNonQueryAsync();
        }
    }

    private sealed record Seed(
        string OwnerUserId,
        Guid ConfigurationId,
        Guid AccountId,
        Guid SavedReviewId,
        Guid NewNameReviewId,
        Guid AuditId);
}

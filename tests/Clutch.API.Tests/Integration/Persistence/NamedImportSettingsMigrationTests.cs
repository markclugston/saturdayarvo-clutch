using Clutch.API.Infrastructure.Identity;
using Clutch.API.Infrastructure.Persistence;
using Clutch.API.Tests.Integration.Accounts;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace Clutch.API.Tests.Integration.Persistence;

[Collection(SqlServerCollection.Name)]
public sealed class NamedImportSettingsMigrationTests(SqlServerFixture fixture)
{
    private const string PrecedingMigration = "20261128024833_ExcludePendingAuthorisations";
    private const string Migration = "20261128192630_NamedImportSettings";
    private const string BankwestJson = """{"dateColumn":2,"descriptionColumn":3,"dateFormat":"dd/MM/yyyy","amountMode":"SeparateIncomingOutgoing","signedAmountColumn":null,"incomingAmountColumn":6,"outgoingAmountColumn":5,"amountColumn":null,"directionColumn":null,"incomingSign":null,"incomingDirectionValue":null,"outgoingDirectionValue":null,"numberFormat":"dot-decimal-comma-grouping","balanceColumn":7}""";
    private static readonly Guid BankwestId = new("6f0d8c0e-2b1a-4c55-9d53-0a6b4f0b7a11");

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task Upgrade_discards_account_settings_seeds_Bankwest_and_remembers_nothing()
    {
        await WithDatabaseAsync(async connectionString =>
        {
            await using var dbContext = CreateDbContext(connectionString);
            await dbContext.Database.MigrateAsync(PrecedingMigration);
            var (ownerUserId, accountId, reviewId) = await SeedPrecedingSchemaAsync(dbContext);

            await dbContext.Database.MigrateAsync(Migration);

            var createdAt = new DateTimeOffset(2026, 11, 29, 0, 0, 0, TimeSpan.Zero);
            Assert.Equal(1, await CountAsync(dbContext, $"SELECT COUNT(*) AS [Value] FROM ImportSettings"));
            Assert.Equal(1, await CountAsync(
                dbContext,
                $"SELECT COUNT(*) AS [Value] FROM ImportSettings WHERE Id = {BankwestId} AND OwnerUserId IS NULL AND Name = {"Bankwest"} AND SchemaVersion = {1} AND SettingsJson = {BankwestJson} AND CreatedAtUtc = {createdAt}"));
            Assert.Equal(1, await CountAsync(
                dbContext,
                $"SELECT COUNT(*) AS [Value] FROM Accounts WHERE Id = {accountId} AND OwnerUserId = {ownerUserId} AND ImportSettingId IS NULL"));
            Assert.Equal(1, await CountAsync(
                dbContext,
                $"SELECT COUNT(*) AS [Value] FROM ImportReviews WHERE Id = {reviewId} AND ImportSettingId IS NULL AND NewImportSettingName IS NULL AND MappingJson IS NOT NULL"));

            Assert.False(await TableExistsAsync(dbContext, "AccountImportSettings"));
        });
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task Schema_enforces_names_sources_owners_and_blanking_on_delete()
    {
        await WithDatabaseAsync(async connectionString =>
        {
            await using var dbContext = CreateDbContext(connectionString);
            await dbContext.Database.MigrateAsync(PrecedingMigration);
            var (ownerUserId, accountId, reviewId) = await SeedPrecedingSchemaAsync(dbContext);
            await dbContext.Database.MigrateAsync(Migration);
            var otherUserId = await AddUserAsync(dbContext);
            var settingId = Guid.NewGuid();
            await InsertSettingAsync(dbContext, settingId, ownerUserId, "My Bank");

            // Case is ignored within one owner, and system names are unique among themselves.
            await Assert.ThrowsAsync<SqlException>(
                () => InsertSettingAsync(dbContext, Guid.NewGuid(), ownerUserId, "MY BANK"));
            await Assert.ThrowsAsync<SqlException>(
                () => InsertSettingAsync(dbContext, Guid.NewGuid(), null, "bankwest"));
            await Assert.ThrowsAsync<SqlException>(
                () => InsertSettingAsync(dbContext, Guid.NewGuid(), ownerUserId, "   "));
            await Assert.ThrowsAsync<SqlException>(
                () => InsertSettingAsync(dbContext, Guid.NewGuid(), "no-such-user", "Orphan"));
            await Assert.ThrowsAsync<SqlException>(() => dbContext.Database.ExecuteSqlInterpolatedAsync(
                $"INSERT INTO ImportSettings (Id, OwnerUserId, Name, SchemaVersion, SettingsJson, CreatedAtUtc) VALUES ({Guid.NewGuid()}, {ownerUserId}, {"Version zero"}, {0}, {"{}"}, {DateTimeOffset.UtcNow})"));
            await InsertSettingAsync(dbContext, Guid.NewGuid(), otherUserId, "My Bank");

            await Assert.ThrowsAsync<SqlException>(() => dbContext.Database.ExecuteSqlInterpolatedAsync(
                $"UPDATE ImportReviews SET ImportSettingId = {settingId}, NewImportSettingName = {"Both"} WHERE Id = {reviewId}"));
            // No foreign key: a review keeps the ID of a setting that is later deleted.
            await dbContext.Database.ExecuteSqlInterpolatedAsync(
                $"UPDATE ImportReviews SET ImportSettingId = {settingId} WHERE Id = {reviewId}");

            await Assert.ThrowsAsync<SqlException>(() => dbContext.Database.ExecuteSqlInterpolatedAsync(
                $"UPDATE Accounts SET ImportSettingId = {Guid.NewGuid()} WHERE Id = {accountId}"));
            await dbContext.Database.ExecuteSqlInterpolatedAsync(
                $"UPDATE Accounts SET ImportSettingId = {settingId} WHERE Id = {accountId}");
            await dbContext.Database.ExecuteSqlInterpolatedAsync(
                $"DELETE FROM ImportSettings WHERE Id = {settingId}");

            Assert.Equal(1, await CountAsync(
                dbContext,
                $"SELECT COUNT(*) AS [Value] FROM Accounts WHERE Id = {accountId} AND ImportSettingId IS NULL"));
            Assert.Equal(1, await CountAsync(
                dbContext,
                $"SELECT COUNT(*) AS [Value] FROM ImportReviews WHERE Id = {reviewId} AND ImportSettingId = {settingId} AND State = {"Ready"}"));
        });
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task Downgrade_removes_new_objects_and_recreates_empty_account_settings()
    {
        await WithDatabaseAsync(async connectionString =>
        {
            await using var dbContext = CreateDbContext(connectionString);
            await dbContext.Database.MigrateAsync(PrecedingMigration);
            var (ownerUserId, accountId, reviewId) = await SeedPrecedingSchemaAsync(dbContext);
            await dbContext.Database.MigrateAsync(Migration);
            var settingId = Guid.NewGuid();
            await InsertSettingAsync(dbContext, settingId, ownerUserId, "My Bank");
            await dbContext.Database.ExecuteSqlInterpolatedAsync(
                $"UPDATE Accounts SET ImportSettingId = {settingId} WHERE Id = {accountId}");

            await dbContext.Database.MigrateAsync(PrecedingMigration);

            Assert.False(await TableExistsAsync(dbContext, "ImportSettings"));
            Assert.True(await TableExistsAsync(dbContext, "AccountImportSettings"));
            Assert.Equal(0, await CountAsync(dbContext, $"SELECT COUNT(*) AS [Value] FROM AccountImportSettings"));
            Assert.Equal(0, await CountAsync(
                dbContext,
                $"SELECT COUNT(*) AS [Value] FROM sys.columns WHERE ([object_id] = OBJECT_ID(N'dbo.Accounts') AND [name] = 'ImportSettingId') OR ([object_id] = OBJECT_ID(N'dbo.ImportReviews') AND [name] IN ('ImportSettingId', 'NewImportSettingName'))"));
            Assert.Equal(1, await CountAsync(
                dbContext,
                $"SELECT COUNT(*) AS [Value] FROM Accounts WHERE Id = {accountId}"));
            Assert.Equal(1, await CountAsync(
                dbContext,
                $"SELECT COUNT(*) AS [Value] FROM ImportReviews WHERE Id = {reviewId}"));

            await dbContext.Database.MigrateAsync();
            Assert.Equal(2, await dbContext.CsvFileConfigurations.CountAsync());
        });
    }

    private static Task<int> CountAsync(AppDbContext dbContext, FormattableString query) =>
        dbContext.Database.SqlQuery<int>(query).SingleAsync();

    private static async Task<bool> TableExistsAsync(AppDbContext dbContext, string table) =>
        await CountAsync(
            dbContext,
            $"SELECT COUNT(*) AS [Value] FROM sys.tables WHERE [name] = {table}") == 1;

    private static Task InsertSettingAsync(
        AppDbContext dbContext,
        Guid id,
        string? ownerUserId,
        string name) =>
        dbContext.Database.ExecuteSqlInterpolatedAsync(
            $"INSERT INTO ImportSettings (Id, OwnerUserId, Name, SchemaVersion, SettingsJson, CreatedAtUtc) VALUES ({id}, {ownerUserId}, {name}, {1}, {BankwestJson}, {DateTimeOffset.UtcNow})");

    private static async Task<(string OwnerUserId, Guid AccountId, Guid ReviewId)> SeedPrecedingSchemaAsync(
        AppDbContext dbContext)
    {
        var ownerUserId = await AddUserAsync(dbContext);
        var accountId = Guid.NewGuid();
        var reviewId = Guid.NewGuid();
        var now = DateTimeOffset.UtcNow;
        // SQL, because the current model has columns the preceding schema lacks.
        await dbContext.Database.ExecuteSqlInterpolatedAsync(
            $"INSERT INTO Accounts (Id, OwnerUserId, Description, CurrencyCode) VALUES ({accountId}, {ownerUserId}, {"Preceding account"}, {"AUD"})");
        await dbContext.Database.ExecuteSqlInterpolatedAsync(
            $"INSERT INTO AccountImportSettings (AccountId, SchemaVersion, SettingsJson, SavedAtUtc) VALUES ({accountId}, {1}, {BankwestJson}, {now})");
        await dbContext.Database.ExecuteSqlInterpolatedAsync(
            $"INSERT INTO ImportReviews (Id, AccountId, ActingUserId, State, CreatedAtUtc, ExpiresAtUtc, SchemaVersion, MappingJson, DuplicateConfirmationRequired) VALUES ({reviewId}, {accountId}, {ownerUserId}, {"Ready"}, {now}, {now.AddMinutes(5)}, {1}, {BankwestJson}, {false})");
        return (ownerUserId, accountId, reviewId);
    }

    private static async Task<string> AddUserAsync(AppDbContext dbContext)
    {
        var userId = Guid.NewGuid().ToString("N");
        var email = $"{userId}@example.test";
        dbContext.Users.Add(new ApplicationUser
        {
            Id = userId,
            UserName = email,
            NormalizedUserName = email.ToUpperInvariant(),
            Email = email,
            NormalizedEmail = email.ToUpperInvariant(),
            EmailConfirmed = true,
            SecurityStamp = Guid.NewGuid().ToString("N"),
            ConcurrencyStamp = Guid.NewGuid().ToString("N"),
        });
        await dbContext.SaveChangesAsync();
        return userId;
    }

    private static AppDbContext CreateDbContext(string connectionString) =>
        new(new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlServer(connectionString)
            .Options);

    private async Task WithDatabaseAsync(Func<string, Task> action)
    {
        var databaseName = $"NamedImportSettings_{Guid.NewGuid():N}";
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
}

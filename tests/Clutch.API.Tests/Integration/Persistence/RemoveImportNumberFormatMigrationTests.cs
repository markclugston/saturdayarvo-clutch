using Clutch.API.Infrastructure.Persistence;
using Clutch.API.Tests.Integration.Accounts;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace Clutch.API.Tests.Integration.Persistence;

[Collection(SqlServerCollection.Name)]
public sealed class RemoveImportNumberFormatMigrationTests(SqlServerFixture fixture)
{
    private const string PrecedingMigration = "20261204214410_AssetNameKeys";
    private const string RemoveMigration = "20261205005550_RemoveImportNumberFormat";
    private const string Kept =
        """{"dateColumn":0,"descriptionColumn":1,"dateFormat":"dd/MM/yyyy","amountMode":"Signed","signedAmountColumn":2,"incomingSign":"Positive","balanceColumn":null}""";

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task Migration_removes_only_the_number_format_and_down_restores_one()
    {
        var databaseName = $"RemoveImportNumberFormat_{Guid.NewGuid():N}";
        var adminConnectionString = new SqlConnectionStringBuilder(fixture.ConnectionString)
        {
            InitialCatalog = "master",
        };
        var targetConnectionString = new SqlConnectionStringBuilder(fixture.ConnectionString)
        {
            InitialCatalog = databaseName,
        };

        await Execute(adminConnectionString.ConnectionString, $"CREATE DATABASE [{databaseName}]");
        try
        {
            await using var dbContext = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>()
                .UseSqlServer(targetConnectionString.ConnectionString)
                .Options);
            await dbContext.Database.MigrateAsync(PrecedingMigration);
            var bankwestBefore = Assert.Single(await MappingsAsync(dbContext));
            // A second configuration, which the seed update does not touch.
            var stored = Kept.Replace(
                ",\"balanceColumn\"",
                ",\"numberFormat\":\"comma-decimal-dot-grouping\",\"balanceColumn\"",
                StringComparison.Ordinal);
            await dbContext.Database.ExecuteSqlAsync(
                $"INSERT INTO CsvFileConfigurations (Id, OwnerUserId, Name, NameKey, SchemaVersion, MappingJson, CreatedAtUtc, Version) VALUES (NEWID(), NULL, 'Other', 'OTHER', 1, {stored}, SYSDATETIMEOFFSET(), 1)");

            // A user who already has the new system name, to be renamed out of its way.
            await dbContext.Database.ExecuteSqlAsync(
                $"INSERT INTO AspNetUsers (Id, EmailConfirmed, PhoneNumberConfirmed, TwoFactorEnabled, LockoutEnabled, AccessFailedCount) VALUES ('owner', 0, 0, 0, 0, 0)");
            await dbContext.Database.ExecuteSqlAsync(
                $"INSERT INTO CsvFileConfigurations (Id, OwnerUserId, Name, NameKey, SchemaVersion, MappingJson, CreatedAtUtc, Version) VALUES (NEWID(), 'owner', 'macquarie bank', 'MACQUARIE BANK', 1, {Kept}, SYSDATETIMEOFFSET(), 1)");

            // The same user already has the first name it would be renamed to.
            await dbContext.Database.ExecuteSqlAsync(
                $"INSERT INTO CsvFileConfigurations (Id, OwnerUserId, Name, NameKey, SchemaVersion, MappingJson, CreatedAtUtc, Version) VALUES (NEWID(), 'owner', 'Macquarie Bank (yours)', 'MACQUARIE BANK (YOURS)', 1, {Kept}, SYSDATETIMEOFFSET(), 1)");

            await dbContext.Database.MigrateAsync(RemoveMigration);

            Assert.Equal(
                ["Macquarie Bank:system", "Macquarie Bank (yours 2):owner", "Macquarie Bank (yours):owner"],
                await dbContext.Database
                    .SqlQuery<string>($"SELECT CONCAT(Name COLLATE DATABASE_DEFAULT, ':', ISNULL(OwnerUserId, 'system')) AS [Value] FROM CsvFileConfigurations WHERE NameKey LIKE 'MACQUARIE%' ORDER BY NameKey")
                    .ToListAsync());

            var after = await MappingsAsync(dbContext);
            Assert.Contains(Kept, after);
            Assert.Contains(
                bankwestBefore.Replace(
                    "\"numberFormat\":\"dot-decimal-comma-grouping\",", string.Empty, StringComparison.Ordinal),
                after);

            await dbContext.Database.MigrateAsync(PrecedingMigration);

            var restored = await MappingsAsync(dbContext);
            Assert.Contains(bankwestBefore, restored);
            // The key comes back with the default value, appended after the others.
            Assert.Contains(
                Kept[..^1] + ",\"numberFormat\":\"dot-decimal-comma-grouping\"}", restored);
        }
        finally
        {
            await Execute(
                adminConnectionString.ConnectionString,
                $"ALTER DATABASE [{databaseName}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE [{databaseName}]");
        }
    }

    private static async Task<List<string>> MappingsAsync(AppDbContext dbContext) =>
        await dbContext.Database
            .SqlQuery<string>($"SELECT MappingJson AS [Value] FROM CsvFileConfigurations")
            .ToListAsync();

    private static async Task Execute(string connectionString, string commandText)
    {
        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = commandText;
        await command.ExecuteNonQueryAsync();
    }
}
